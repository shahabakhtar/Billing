using System.Text.Json.Nodes;
using Billing.Application.Abstractions;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;

namespace Billing.Application.Services;

public sealed class PolarWebhookService
{
    private readonly IPolarClient _polar;
    private readonly IGatewayRepository _gateways;
    private readonly IWebhookEventRepository _webhookEvents;
    private readonly PaymentService _payments;
    private readonly PolarPaymentService _polarPayments;
    private readonly ILogger<PolarWebhookService> _logger;

    public PolarWebhookService(
        IPolarClient polar,
        IGatewayRepository gateways,
        IWebhookEventRepository webhookEvents,
        PaymentService payments,
        PolarPaymentService polarPayments,
        ILogger<PolarWebhookService> logger)
    {
        _polar = polar;
        _gateways = gateways;
        _webhookEvents = webhookEvents;
        _payments = payments;
        _polarPayments = polarPayments;
        _logger = logger;
    }

    public bool VerifySignature(string webhookId, string webhookTimestamp, string webhookSignature, string rawBody)
        => _polar.VerifyWebhookSignature(webhookId, webhookTimestamp, webhookSignature, rawBody);

    /// <summary>
    /// Processes one webhook event. Idempotent: a duplicate event (same gateway + externalEventId) is ignored.
    /// Returns false when the event is already processed, true when it was handled or intentionally skipped.
    /// </summary>
    public async Task<bool> ProcessAsync(string externalEventId, string eventType, string rawBody, CancellationToken ct = default)
    {
        var gateway = await _gateways.GetBySpec(new GatewaySpecification { Code = BillingGateways.Polar })
            ?? throw new InvalidOperationException("Polar gateway not found in database.");

        // Idempotency: check whether this event was already processed.
        if (await _webhookEvents.IsAlreadyProcessedAsync(BillingGateways.Polar, externalEventId, ct))
            return false;

        // Record the event (pending) so duplicates arriving in parallel see it.
        var webhookEvent = new BillingWebhookEvent
        {
            Id = Guid.NewGuid(),
            GatewayCode = BillingGateways.Polar,
            ExternalEventId = externalEventId,
            EventType = eventType,
            ReceivedAt = DateTime.UtcNow
        };

        switch (eventType)
        {
            case "order.paid":
                await HandleOrderPaidAsync(webhookEvent, rawBody, gateway.Id, ct);
                break;

            case "order.refunded":
                _logger.LogInformation("Polar order.refunded event {EventId} received but not yet handled.", externalEventId);
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                break;

            case "dispute.created":
                _logger.LogWarning("Polar dispute.created event {EventId}: manual review required.", externalEventId);
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                break;

            default:
                _logger.LogDebug("Polar webhook event type {EventType} ignored.", eventType);
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                break;
        }

        await _webhookEvents.Add(webhookEvent);
        return true;
    }

    #region Private helpers

    private async Task HandleOrderPaidAsync(BillingWebhookEvent webhookEvent, string rawBody, Guid gatewayId, CancellationToken ct)
    {
        var root = JsonNode.Parse(rawBody)?["data"];
        var externalOrderId = root?["id"]?.GetValue<string>();
        var metadata = root?["metadata"];
        // The invoice UUID is stored in checkout metadata as "invoice_id"
        var invoiceIdStr = metadata?["invoice_id"]?.GetValue<string>();

        if (externalOrderId == null || invoiceIdStr == null || !Guid.TryParse(invoiceIdStr, out var invoiceId))
        {
            webhookEvent.Error = "Missing invoice_id or order id in order.paid payload.";
            webhookEvent.ProcessedAt = DateTime.UtcNow;
            _logger.LogError("Polar order.paid event {EventId}: {Error}", webhookEvent.ExternalEventId, webhookEvent.Error);
            return;
        }

        webhookEvent.BillingInvoiceId = invoiceId;
        await SaveOrderCustomerAsync(root?["customer_id"]?.GetValue<string>(), invoiceId, webhookEvent.ExternalEventId, ct);

        var paidAtStr = root?["created_at"]?.GetValue<string>();
        var paidAt = paidAtStr != null && DateTime.TryParse(paidAtStr, out var parsedPaidAt)
            ? parsedPaidAt.ToUniversalTime()
            : DateTime.UtcNow;

        try
        {
            await _payments.ApplyOnlinePaymentAsync(invoiceId, gatewayId, externalOrderId, paidAt, ct);
            webhookEvent.ProcessedAt = DateTime.UtcNow;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            webhookEvent.Error = ex.Message;
            _logger.LogError(ex, "Polar order.paid event {EventId}: failed to apply payment for invoice {InvoiceId}.",
                webhookEvent.ExternalEventId, invoiceId);
        }
    }

    // Saving the customer must never stop the payment from being applied.
    private async Task SaveOrderCustomerAsync(string? customerId, Guid invoiceId, string externalEventId, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(customerId))
            return;
        try
        {
            await _polarPayments.SaveOrderCustomerAsync(invoiceId, customerId, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Polar order.paid event {EventId}: could not save customer {CustomerId}.", externalEventId, customerId);
        }
    }

    #endregion
}

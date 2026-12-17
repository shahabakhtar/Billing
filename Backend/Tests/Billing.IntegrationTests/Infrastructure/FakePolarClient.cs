using Billing.Application.Abstractions;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>
/// Test double for IPolarClient. All calls succeed by default; individual properties can be set per test
/// to simulate card-declined, 3DS required, gateway flag missing, or no saved card.
/// </summary>
public sealed class FakePolarClient : IPolarClient
{
    public bool HasSavedCard { get; set; } = false;
    public PolarChargeResult ChargeResult { get; set; } = new(true, false, false, null);
    public bool ThrowOnCharge { get; set; } = false;

    public List<string> CreatedCustomerIds { get; } = [];
    public List<Guid> ChargedInvoiceIds { get; } = [];

    public Task<PolarCustomer> GetOrCreateCustomerAsync(Guid organizationId, string organizationName, string ownerEmail, CancellationToken ct = default)
    {
        var id = $"polar_cu_{organizationId:N}";
        CreatedCustomerIds.Add(id);
        return Task.FromResult(new PolarCustomer(id));
    }

    public Task<PolarCheckoutSession> CreateCheckoutAsync(string customerId, decimal amount, string currency, Guid invoiceId, string invoiceNumber, string successUrl, CancellationToken ct = default)
        => Task.FromResult(new PolarCheckoutSession($"session_{invoiceId:N}", $"https://sandbox.polar.sh/checkout/fake_{invoiceId:N}"));

    public Task<PolarChargeResult> ChargeOffSessionAsync(string customerId, decimal amount, string currency, Guid invoiceId, string invoiceNumber, CancellationToken ct = default)
    {
        ChargedInvoiceIds.Add(invoiceId);
        if (ThrowOnCharge)
            throw new HttpRequestException("Polar is unavailable.");
        return Task.FromResult(ChargeResult);
    }

    public Task<bool> HasSavedPaymentMethodAsync(string customerId, CancellationToken ct = default)
        => Task.FromResult(HasSavedCard);

    public bool VerifyWebhookSignature(string webhookId, string webhookTimestamp, string webhookSignature, string rawBody)
        => true;
}

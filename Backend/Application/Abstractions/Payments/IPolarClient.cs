namespace Billing.Application.Abstractions;

public sealed record PolarCustomer(string Id);

public sealed record PolarCheckoutSession(string Id, string Url);

public interface IPolarClient
{
    /// <summary>Gets the existing customer for this external id, or creates one if it doesn't exist yet.</summary>
    Task<PolarCustomer> GetOrCreateCustomerAsync(Guid organizationId, string organizationName, string ownerEmail, CancellationToken ct = default);

    /// <summary>Creates a one-time checkout session for the given customer and amount.</summary>
    Task<PolarCheckoutSession> CreateCheckoutAsync(string customerId, decimal amount, string currency, Guid invoiceId, string invoiceNumber, string successUrl, CancellationToken ct = default);

    /// <summary>Verifies a Standard Webhooks HMAC-SHA256 signature and returns the raw body for further processing.</summary>
    bool VerifyWebhookSignature(string webhookId, string webhookTimestamp, string webhookSignature, string rawBody);
}

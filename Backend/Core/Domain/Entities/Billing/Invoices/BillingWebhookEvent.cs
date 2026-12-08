using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingWebhookEvent : IEntity, IFinancialRecord
{
    public Guid Id { get; set; }
    public string GatewayCode { get; set; } = string.Empty;
    public string ExternalEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public Guid? BillingInvoiceId { get; set; }
    public DateTime ReceivedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string? Error { get; set; }
}

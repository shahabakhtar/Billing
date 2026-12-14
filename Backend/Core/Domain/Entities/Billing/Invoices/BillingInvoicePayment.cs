using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities.Files;

namespace Billing.Core.Domain.Entities.Billing;

public enum PaymentStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2
}

public class BillingInvoicePayment : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public Guid BillingGatewayId { get; set; }
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    public PaymentStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? FailureReason { get; set; }
    /// <summary>The gateway's payment id, or for cash an optional receipt or deposit slip number.</summary>
    public string? ExternalPaymentId { get; set; }
    public string? Notes { get; set; }
    public Guid? AttachmentFileId { get; set; }
    public AppFile? Attachment { get; set; }
    /// <summary>The admin who entered a cash payment; empty for online payments.</summary>
    public Guid? RecordedBy { get; set; }
}

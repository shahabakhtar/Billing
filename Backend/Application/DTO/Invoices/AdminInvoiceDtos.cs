using Billing.Core.Domain.Entities.Emails;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

public sealed class AdminInvoiceListItemDto : OrganizationInvoiceDto
{
    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
}

public sealed class AdminInvoiceDetailsDto
{
    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public SubscriptionStatus SubscriptionStatus { get; set; }
    /// <summary>The invoice as it was issued; the same words as the PDF.</summary>
    public OrganizationInvoiceDetailsDto Invoice { get; set; } = null!;
    public InvoicePaymentDto? Payment { get; set; }
    public InvoiceDueDateDto DueDate { get; set; } = null!;
    /// <summary>The newest email that carried this invoice; null when it was never emailed.</summary>
    public InvoiceEmailDto? LastEmail { get; set; }
}

public sealed class InvoiceEmailDto
{
    public string ToEmail { get; set; } = string.Empty;
    public string ToName { get; set; } = string.Empty;
    public EmailOutboxStatus Status { get; set; }
    public DateTime QueuedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? LastError { get; set; }
}

public sealed class ResendInvoiceEmailResultDto
{
    public string ToEmail { get; set; } = string.Empty;
    public string ToName { get; set; } = string.Empty;
}

/// <summary>What the extend and cancel dialogs need: the dates they offer and what the invoice already went through.</summary>
public sealed class InvoiceDueDateDto
{
    public DateOnly OriginalDueOn { get; set; }
    /// <summary>The latest due date allowed, 7 days after the first invoice's original due date.</summary>
    public DateOnly LatestDueOn { get; set; }
    /// <summary>First or renewal, unpaid, and still on or before its due date.</summary>
    public bool CanChange { get; set; }
    /// <summary>Like CanChange, and an Extras invoice too: it is cancelled with a reason only.</summary>
    public bool CanCancel { get; set; }
    public bool CanReissue { get; set; }
    public bool IsExtended { get; set; }
    public int ExtendedDays { get; set; }
    public string? ExtensionReason { get; set; }
    public string? ReplacesNumber { get; set; }
    public string? ReplacedByNumber { get; set; }
    public string? CancelReason { get; set; }
}

public sealed class InvoicePaymentDto
{
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    public DateTime PaidAt { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public string? RecordedByName { get; set; }
    public DateTime RecordedAt { get; set; }
    public InvoiceReceiptDto? Receipt { get; set; }
}

public sealed class InvoiceReceiptDto
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
}

/// <summary>What the Record payment dialog shows: the dates it accepts and what paying on the chosen one does.</summary>
public sealed class RecordPaymentOptionsDto
{
    public Guid InvoiceId { get; set; }
    public string Number { get; set; } = string.Empty;
    public InvoiceKind Kind { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public BillingInterval Interval { get; set; }
    public DateOnly EarliestDate { get; set; }
    /// <summary>Today, or the invoice's last payable day when that has passed.</summary>
    public DateOnly LatestDate { get; set; }
    public DateOnly PaymentDate { get; set; }
    /// <summary>The period paying on <see cref="PaymentDate"/> starts.</summary>
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodLastDay { get; set; }
    public bool EndsTrial { get; set; }
    /// <summary>Such as "5 extra Suite users"; empty when the invoice has no extras.</summary>
    public string Extras { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
}

public sealed class RecordPaymentRequest
{
    public DateOnly? PaymentDate { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
}

public sealed class ExtendDueDateRequest
{
    public int Days { get; set; }
    public string? Reason { get; set; }
}

public enum InvoiceCancelChoice
{
    IssueNewInvoice = 0,
    CancelSubscription = 1
}

public sealed class CancelInvoiceRequest
{
    public string? Reason { get; set; }
    public InvoiceCancelChoice Choice { get; set; }
    /// <summary>The replacement's due date; required when a new invoice is issued.</summary>
    public DateOnly? DueOn { get; set; }
}

public sealed class CancelInvoiceResultDto
{
    public Guid? NewInvoiceId { get; set; }
    public string? NewInvoiceNumber { get; set; }
}

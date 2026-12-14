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

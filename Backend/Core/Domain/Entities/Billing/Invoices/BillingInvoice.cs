using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum InvoiceKind
{
    First = 0,
    Renewal = 1,
    Extras = 2,
    PlanChange = 3,
    Manual = 4
}

public enum InvoiceStatus
{
    Open = 0,
    Overdue = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Expired = 4,
    Voided = 5,
    Cancelled = 6
}

/// <summary>Frozen once issued: plan, seller and payer details are copied as text so later edits never change it.</summary>
public class BillingInvoice : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public Guid? BillingPlanVersionId { get; set; }
    public Guid? BillingPlanPriceId { get; set; }

    public string Number { get; set; } = string.Empty;
    public InvoiceKind Kind { get; set; }
    public InvoiceStatus Status { get; set; }
    public Currency Currency { get; set; }
    public decimal Total { get; set; }

    public string PlanNameSnapshot { get; set; } = string.Empty;
    public int VersionNumberSnapshot { get; set; }
    public string RegionCodeSnapshot { get; set; } = string.Empty;
    public BillingInterval IntervalSnapshot { get; set; }

    public string SellerName { get; set; } = string.Empty;
    public string SellerAddress { get; set; } = string.Empty;
    public string SellerEmail { get; set; } = string.Empty;
    public string PayerName { get; set; } = string.Empty;
    public string PayerAddress { get; set; } = string.Empty;
    public string PayerEmail { get; set; } = string.Empty;

    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public DateTime IssuedAt { get; set; }
    /// <summary>Renewal invoices only; a replacement copies it from the invoice it replaces.</summary>
    public DateOnly? DueOn { get; set; }
    public DateTime? PaidAt { get; set; }

    public Guid? ReplacesInvoiceId { get; set; }
    public BillingInvoice? ReplacesInvoice { get; set; }

    public DateTime? VoidedAt { get; set; }
    public Guid? VoidedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public string? StatusReason { get; set; }

    public string ExternalInvoiceId { get; set; } = string.Empty;

    public List<BillingInvoiceLine> Lines { get; set; } = [];
    public uint Version { get; set; }
}

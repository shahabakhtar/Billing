using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum InvoiceKind
{
    /// <summary>The first plan of a new subscription, including a return after cancellation. Due on issue, or on the trial end date when a trial applies.</summary>
    First = 0,
    /// <summary>The same plan repeating for another cycle. Due 7 days after issue (the grace period); the only kind that can be extended.</summary>
    Renewal = 1,
    /// <summary>Extra units bought during a cycle, prorated from the issue date. Due on issue; nothing is granted until paid.</summary>
    Extras = 2,
    /// <summary>A move to a different plan, by the customer or an admin. Due on issue, no grace; the new cycle starts on the payment date.</summary>
    PlanChange = 3,
    /// <summary>Issued by hand by an admin, with or without a plan, e.g. after the system stopped issuing invoices.</summary>
    Manual = 4
}

public enum InvoiceStatus
{
    /// <summary>Issued and the due date has not passed. Payable.</summary>
    Open = 0,
    /// <summary>The due date has passed unpaid. Still payable until the interval ends; paying then restarts the cycle on the payment date.</summary>
    Overdue = 1,
    /// <summary>Part of the amount is recorded. Not used yet.</summary>
    PartiallyPaid = 2,
    /// <summary>The full amount is recorded. The subscription becomes Active and anything bought is granted.</summary>
    Paid = 3,
    /// <summary>The interval ended unpaid. No longer payable; the subscription is Canceled and the system issues no new invoice.</summary>
    Expired = 4,
    /// <summary>Issued by mistake, or its plan was switched off before it was paid. Nothing is owed and nothing replaces it.</summary>
    Voided = 5,
    /// <summary>Replaced by a new invoice, or its subscription was superseded by a plan change. No longer payable.</summary>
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
    /// <summary>The gateway whose price the invoice was issued at. Empty only on a manual invoice without a plan.</summary>
    public Guid? BillingGatewayId { get; set; }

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
    /// <summary>Renewal: issue + grace days. First with a trial: the trial end. Otherwise the issue date. A replacement copies it.</summary>
    public DateOnly DueOn { get; set; }
    /// <summary>The due date before any extension.</summary>
    public DateOnly OriginalDueOn { get; set; }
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

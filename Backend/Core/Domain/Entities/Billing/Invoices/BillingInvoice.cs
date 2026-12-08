using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum InvoiceKind
{
    Renewal = 0,
    MidCycleSeatPurchase = 1,
    PlanUpgrade = 2,
    OneOff = 3
}

public enum InvoiceStatus
{
    Draft = 0,
    Open = 1,
    Paid = 2,
    Void = 3,
    Uncollectible = 4
}

public class BillingInvoice : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public Guid BillingPlanPriceId { get; set; }

    public string Number { get; set; } = string.Empty;
    public InvoiceKind Kind { get; set; }
    public InvoiceStatus Status { get; set; }
    public Currency Currency { get; set; }

    public string PlanNameSnapshot { get; set; } = string.Empty;
    public int VersionNumberSnapshot { get; set; }
    public string RegionCodeSnapshot { get; set; } = string.Empty;
    public BillingInterval IntervalSnapshot { get; set; }
    public SeatBillingModel SeatBillingModelSnapshot { get; set; }
    public int BilledSeatsSnapshot { get; set; }
    public decimal BaseAmount { get; set; }
    public decimal? ExtraSeatAmountSnapshot { get; set; }
    public int ExtraSeatCount { get; set; }

    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public string? TaxLabel { get; set; }
    public decimal Total { get; set; }

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string ExternalInvoiceId { get; set; } = string.Empty;

    public List<BillingInvoiceLine> Lines { get; set; } = [];
    public uint Version { get; set; }
}

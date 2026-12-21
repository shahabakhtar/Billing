using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum FeatureAdjustmentStatus
{
    PendingPayment = 0,
    Active = 1,
    Cancelled = 2,
    /// <summary>Bought for an earlier cycle; the renewal carries it into the new cycle as a new row.</summary>
    Ended = 3
}

public class TenantFeatureAdjustment : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public TenantSubscription Subscription { get; set; } = null!;

    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;

    /// <summary>Units, not packs: what the limits add.</summary>
    public int Quantity { get; set; }
    /// <summary>The price of one pack when it was bought (the name predates pack pricing).</summary>
    public decimal UnitPriceSnapshot { get; set; }
    public decimal FullPeriodAmount { get; set; }
    public decimal ChargedAmount { get; set; }

    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public int? PeriodDays { get; set; }
    public int? RemainingDays { get; set; }
    public decimal? ProrationFactor { get; set; }

    public FeatureAdjustmentStatus Status { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice BillingPlanPrice { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public uint Version { get; set; }
}

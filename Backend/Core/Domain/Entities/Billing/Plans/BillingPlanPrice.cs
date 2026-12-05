using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum BillingInterval
{
    Monthly = 0,
    Quarterly = 1,
    Yearly = 2
}

public class BillingPlanPrice : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; } = null!;
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; } = null!;

    public BillingInterval Interval { get; set; }
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public decimal? ExtraSeatAmount { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }
    public Guid? ReplacedPriceId { get; set; }
    public BillingPlanPrice? ReplacedPrice { get; set; }

    public List<BillingPlanPriceGateway> Gateways { get; set; } = [];
}

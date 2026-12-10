using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>What the plan costs in one region when paid through one gateway. The currency is the region's.</summary>
public class BillingPlanPrice : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; } = null!;
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; } = null!;
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; } = null!;

    public Currency Currency { get; set; }
    public decimal Amount { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }
    public Guid? ReplacedPriceId { get; set; }
    public BillingPlanPrice? ReplacedPrice { get; set; }

    public List<BillingPlanPriceFeatureExtra> FeatureExtras { get; set; } = [];
}

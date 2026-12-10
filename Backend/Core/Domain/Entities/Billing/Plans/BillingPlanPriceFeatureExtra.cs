using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Price of one extra unit of a plan feature for one region and gateway; its currency is the price's.</summary>
public class BillingPlanPriceFeatureExtra : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice Price { get; set; } = null!;
    public Guid BillingPlanFeatureId { get; set; }
    public BillingPlanFeature PlanFeature { get; set; } = null!;
    public decimal ExtraUnitAmount { get; set; }
}

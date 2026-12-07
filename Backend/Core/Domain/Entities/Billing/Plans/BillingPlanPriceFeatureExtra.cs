using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanPriceFeatureExtra : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public Guid BillingPlanFeatureId { get; set; }
    public BillingPlanFeature PlanFeature { get; set; } = null!;
    public decimal ExtraUnitAmount { get; set; }
}

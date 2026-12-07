using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanApplicationId { get; set; }
    public BillingPlanApplication PlanApplication { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;

    public bool IsEnabled { get; set; }
    public int? Quantity { get; set; }
    public bool IsAdjustable { get; set; }
}

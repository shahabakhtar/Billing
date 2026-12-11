using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Copied plan feature. Features not in the plan are copied too with IsEnabled false, so the product can lock or hide them.</summary>
public class SubscriptionPlanFeature : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public Guid SubscriptionPlanApplicationId { get; set; }
    public SubscriptionPlanApplication PlanApplication { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;
    public bool IsEnabled { get; set; }
    /// <summary>Quota features only. Unlimited has no Quantity and sells no extras.</summary>
    public bool IsUnlimited { get; set; }
    public int? Quantity { get; set; }
    public int MaxAdditionalQuantity { get; set; }
    public int AdditionalQuantityStep { get; set; } = 1;
    /// <summary>Copied from the plan version onto the users feature only.</summary>
    public SeatBillingModel? SeatBillingModel { get; set; }
}

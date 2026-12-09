using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Only changes the labels on screen (Minimum users vs Included users); both are billed from Quantity.</summary>
public enum SeatBillingModel
{
    PerSeat = 0,
    SeatBundle = 1
}

public class BillingPlanFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanApplicationId { get; set; }
    public BillingPlanApplication PlanApplication { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;

    public bool IsEnabled { get; set; }
    /// <summary>Quota features only. Unlimited has no Quantity and sells no extras.</summary>
    public bool IsUnlimited { get; set; }
    public int? Quantity { get; set; }
    public int MaxAdditionalQuantity { get; set; }
    public int AdditionalQuantityStep { get; set; } = 1;
    /// <summary>Set only on the users feature.</summary>
    public SeatBillingModel? SeatBillingModel { get; set; }
}

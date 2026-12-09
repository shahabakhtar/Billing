using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Copied extra unit price of one feature; its currency is the price row's.</summary>
public class SubscriptionPlanPriceFeatureExtra : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public Guid SubscriptionPlanPriceId { get; set; }
    public SubscriptionPlanPrice Price { get; set; } = null!;
    public Guid SubscriptionPlanFeatureId { get; set; }
    public SubscriptionPlanFeature Feature { get; set; } = null!;
    public decimal ExtraUnitAmount { get; set; }
}

using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>The subscription's own copy of its plan price. Never changes; a renewal is a new subscription with a new copy.</summary>
public class SubscriptionPlanPrice : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public TenantSubscription Subscription { get; set; } = null!;
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; } = null!;
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; } = null!;
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public BillingInterval Interval { get; set; }
    public List<SubscriptionPlanPriceFeatureExtra> FeatureExtras { get; set; } = [];
}

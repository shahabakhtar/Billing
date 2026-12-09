using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class SubscriptionPlanApplication : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public TenantSubscription Subscription { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public int SortOrder { get; set; }
    public List<SubscriptionPlanFeature> Features { get; set; } = [];
}

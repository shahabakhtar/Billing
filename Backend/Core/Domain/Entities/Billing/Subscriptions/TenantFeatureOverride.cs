using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class TenantFeatureOverride : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingFeatureId { get; set; }
    public BillingFeature BillingFeature { get; set; } = null!;
    public int ExtraQuantity { get; set; }
    public DateTime? EndsAt { get; set; }
}

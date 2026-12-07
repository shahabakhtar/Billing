using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class TenantFeatureOverride : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;
    public int ExtraQuantity { get; set; }
    public DateTime? EndsAt { get; set; }
}

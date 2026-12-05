using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; } = null!;
    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;

    public bool IsEnabled { get; set; }
    public int? Quantity { get; set; }
    public bool IsAdjustable { get; set; }
    public decimal? ExtraUnitAmount { get; set; }
}

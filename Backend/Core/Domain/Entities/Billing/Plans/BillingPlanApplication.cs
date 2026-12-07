using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanApplication : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public int SortOrder { get; set; }

    public List<BillingPlanFeature> Features { get; set; } = [];
    public List<BillingPlanPresentation> Presentations { get; set; } = [];
}

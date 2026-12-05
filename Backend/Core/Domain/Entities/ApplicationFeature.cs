using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Entities;

public class ApplicationFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BillingFeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum BillingFeatureKind
{
    Boolean = 0,
    Quota = 1,
    Metered = 2
}

public class BillingFeature : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BillingFeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

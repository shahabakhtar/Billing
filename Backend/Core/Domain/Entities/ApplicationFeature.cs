using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public enum FeatureKind
{
    Boolean = 0,
    Quota = 1
}

public class ApplicationFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public FeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

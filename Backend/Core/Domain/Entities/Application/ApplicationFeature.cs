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
    /// <summary>Every plan that includes the application must include this feature. It can never be disabled.</summary>
    public bool IsMandatory { get; set; }
    public int SortOrder { get; set; }
    /// <summary>A plan can include this feature only if it includes the parent too. One level, within one application.</summary>
    public Guid? ParentFeatureId { get; set; }
    public ApplicationFeature? ParentFeature { get; set; }

    /// <summary>Switched off for every organization at once, without touching plans, subscriptions or invoices. Set by admins, never by the seeder.</summary>
    public bool IsDisabled { get; set; }
    public FeatureDisabledReason? DisabledReason { get; set; }
    /// <summary>Shown to customers while the feature is disabled.</summary>
    public string? DisabledMessage { get; set; }
    /// <summary>Once this time passes the feature counts as enabled again, without anyone enabling it.</summary>
    public DateTime? DisabledUntil { get; set; }
    public DateTime? DisabledAt { get; set; }
    public Guid? DisabledBy { get; set; }

    public bool IsDisabledAt(DateTime now) => IsDisabled && (DisabledUntil == null || DisabledUntil > now);
}

public enum FeatureDisabledReason
{
    /// <summary>Planned work.</summary>
    Maintenance = 0,
    /// <summary>Broken, or an outage.</summary>
    Incident = 1,
    /// <summary>A vulnerability is being fixed.</summary>
    Security = 2,
    /// <summary>Being retired.</summary>
    Deprecated = 3,
    /// <summary>Anything else; a message is required.</summary>
    Other = 4
}

public enum ApplicationFeatureChange
{
    Disabled = 0,
    Enabled = 1,
    /// <summary>Its end time passed and the background job enabled it. No person is recorded.</summary>
    EnabledAutomatically = 2
}

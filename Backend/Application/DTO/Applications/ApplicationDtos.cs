using Billing.Core.Domain.Entities;

namespace Billing.Application.DTO;

/// <summary>A product. Applications are defined in code; admins can only view them.</summary>
public sealed class ApplicationDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int FeatureCount { get; set; }
    /// <summary>Features disabled right now; a disable whose end time has passed is not counted.</summary>
    public int DisabledFeatureCount { get; set; }
}

public sealed class ApplicationDetailsDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<ApplicationFeatureDto> Features { get; set; } = [];
}

public sealed class ApplicationFeatureDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public FeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    public bool IsMandatory { get; set; }
    /// <summary>The feature that must be in a plan for this one to be in it. While the parent is disabled, this one is off too.</summary>
    public Guid? ParentFeatureId { get; set; }
    /// <summary>Disabled right now. False once <see cref="DisabledUntil"/> has passed, even before anyone enables it.</summary>
    public bool IsDisabled { get; set; }
    public FeatureDisabledReason? DisabledReason { get; set; }
    public string? DisabledMessage { get; set; }
    public DateTime? DisabledUntil { get; set; }
    public DateTime? DisabledAt { get; set; }
    public string? DisabledByName { get; set; }
}

public sealed class ApplicationFeatureHistoryDto
{
    public Guid Id { get; set; }
    public ApplicationFeatureChange Change { get; set; }
    public FeatureDisabledReason? Reason { get; set; }
    public string? Message { get; set; }
    public DateTime? Until { get; set; }
    public DateTime ChangedAt { get; set; }
    /// <summary>Empty when the change was automatic.</summary>
    public string? ChangedByName { get; set; }
}

public sealed class DisableFeatureRequest
{
    public FeatureDisabledReason? Reason { get; set; }
    /// <summary>Shown to customers. Required when the reason is Other.</summary>
    public string? Message { get; set; }
    /// <summary>Optional. Must be in the future; the feature counts as enabled again after it.</summary>
    public DateTime? Until { get; set; }
}

using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

/// <summary>An active application and its features, for the applications step of the plan stepper.</summary>
public sealed class PlanCatalogApplicationDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<PlanCatalogFeatureDto> Features { get; set; } = [];
}

public sealed class PlanCatalogFeatureDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public FeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    public bool IsMandatory { get; set; }
    public bool IsUsers { get; set; }
    /// <summary>The feature that must be in the plan for this one to be in it.</summary>
    public Guid? ParentFeatureId { get; set; }
}

public sealed class PlanApplicationsDto
{
    public Guid PlanId { get; set; }
    public BillingPlanVersionStatus Status { get; set; }
    public SeatBillingModel SeatBillingModel { get; set; }
    public uint RowVersion { get; set; }

    // In plan order.
    public List<PlanApplicationDto> Applications { get; set; } = [];
}

public sealed class PlanApplicationDto
{
    public Guid ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<PlanFeatureDto> Features { get; set; } = [];
}

public sealed class PlanFeatureDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public FeatureKind Kind { get; set; }
    public bool IsMandatory { get; set; }
    public bool IsEnabled { get; set; }
    public bool IsUnlimited { get; set; }
    public int? Quantity { get; set; }
    public int MaxAdditionalQuantity { get; set; }
    public int AdditionalQuantityStep { get; set; }
}

/// <summary>The whole applications step: every application in the plan, in order, with its features. Replaces what was saved before.</summary>
public sealed class SavePlanApplicationsRequest
{
    public List<SavePlanApplicationRequest> Applications { get; set; } = [];

    // The rowVersion the admin loaded. Left out, the save is not checked against other admins' changes.
    public uint? RowVersion { get; set; }
}

public sealed class SavePlanApplicationRequest
{
    public Guid ApplicationId { get; set; }
    public List<SavePlanFeatureRequest> Features { get; set; } = [];
}

/// <summary>A feature left out of the list is not in the plan. On/off features take no numbers.</summary>
public sealed class SavePlanFeatureRequest
{
    public Guid ApplicationFeatureId { get; set; }
    public bool IsEnabled { get; set; }
    public bool IsUnlimited { get; set; }
    public int? Quantity { get; set; }
    public int MaxAdditionalQuantity { get; set; }
    public int AdditionalQuantityStep { get; set; } = 1;
}

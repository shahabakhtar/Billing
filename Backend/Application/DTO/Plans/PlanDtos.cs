using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

/// <summary>An organization whose current subscription is on the plan, for the plan's page.</summary>
public sealed class PlanOrganizationDto
{
    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; } = "";
    public Guid SubscriptionId { get; set; }
    public SubscriptionStatus Status { get; set; }
    public string RegionName { get; set; } = "";
    public string GatewayName { get; set; } = "";
    public DateOnly CurrentPeriodStart { get; set; }
    public DateOnly CurrentPeriodEnd { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public DateTime StartedAt { get; set; }
}

/// <summary>A row of the plans list. Applications and prices are only counted here; read one plan for them.</summary>
public sealed class PlanDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public BillingInterval Interval { get; set; }
    public bool IsActive { get; set; }
    public bool IsPublic { get; set; }
    public bool IsUnrestricted { get; set; }
    public DateTime CreatedAt { get; set; }
    public int CurrentSubscriptionCount { get; set; }
    public PlanVersionSummaryDto CurrentVersion { get; set; } = new();
}

public sealed class PlanVersionSummaryDto
{
    public int VersionNumber { get; set; }

    // Draft until published; a draft can still be incomplete.
    public BillingPlanVersionStatus Status { get; set; }
    public int TrialDays { get; set; }
    public int ApplicationCount { get; set; }

    // In plan order.
    public List<string> ApplicationNames { get; set; } = [];
    public int ActivePriceCount { get; set; }
    public DateTime? PublishScheduledAt { get; set; }
}

/// <summary>One whole plan: its basics and its current version with the applications, features and prices.</summary>
public sealed class PlanDetailsDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BillingInterval Interval { get; set; }
    public bool IsActive { get; set; }
    public bool IsPublic { get; set; }

    // Read-only: the server refuses every change to it.
    public bool IsUnrestricted { get; set; }

    // Any subscription ever, of any status: the interval and code are locked once there is one.
    public bool HasSubscriptions { get; set; }

    // For the switch-off warning.
    public int CurrentSubscriptionCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Sent back on save so a save from an out-of-date copy is refused.
    public uint RowVersion { get; set; }

    public PlanVersionDto CurrentVersion { get; set; } = new();
}

public sealed class PlanVersionDto
{
    public Guid Id { get; set; }
    public int VersionNumber { get; set; }
    public BillingPlanVersionStatus Status { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime? PublishScheduledAt { get; set; }
    public int TrialDays { get; set; }
    public SeatBillingModel SeatBillingModel { get; set; }

    // In plan order.
    public List<PlanApplicationDto> Applications { get; set; } = [];

    // Every price row, newest first within each region and gateway; switched-off and replaced rows included.
    public List<PlanPriceDto> Prices { get; set; } = [];
}

/// <summary>
/// The whole plan, to create or edit it. A draft may be saved incomplete; publishing checks it. On a published plan
/// the applications and features can't change, a new region and gateway adds a price, a changed amount replaces the
/// price (the old row is kept), and a price left out is not touched.
/// </summary>
public sealed class SavePlanRequest
{
    public string Name { get; set; } = string.Empty;

    // Optional. Stored in capitals. Left out, the code is made from the name. It cannot change once any organization has subscribed.
    public string? Code { get; set; }
    public string? Description { get; set; }
    public BillingInterval Interval { get; set; }
    public bool IsPublic { get; set; }

    // Edit only: the rowVersion the admin loaded. Left out, the save is not checked against other admins' changes.
    public uint? RowVersion { get; set; }

    // Left out on an edit, the version is not touched.
    public SavePlanVersionRequest? CurrentVersion { get; set; }
}

public sealed class SavePlanVersionRequest
{
    public int TrialDays { get; set; }

    // Per seat or bundle, for the whole plan. Locked once the plan is published.
    public SeatBillingModel SeatBillingModel { get; set; }

    // Left out (null) on an edit, the applications or prices are not touched; an empty list removes them from a draft.
    public List<SavePlanApplicationRequest>? Applications { get; set; }
    public List<SavePlanPriceRequest>? Prices { get; set; }
}

public sealed class PlanNameTakenDto
{
    public bool Taken { get; set; }
}

public sealed class PlanCodeTakenDto
{
    public bool Taken { get; set; }
}

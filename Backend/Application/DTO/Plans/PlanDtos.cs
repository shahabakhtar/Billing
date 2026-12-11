using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

public sealed class PlanDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public BillingInterval Interval { get; set; }
    public bool IsActive { get; set; }
    public bool IsPublic { get; set; }
    public BillingPlanVersionStatus Status { get; set; }
    public int TrialDays { get; set; }
    public int ApplicationCount { get; set; }
    public int PriceCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class PlanDetailsDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BillingInterval Interval { get; set; }
    public bool IsActive { get; set; }
    public bool IsPublic { get; set; }
    public BillingPlanVersionStatus Status { get; set; }
    public int VersionNumber { get; set; }
    public int TrialDays { get; set; }
    public SeatBillingModel SeatBillingModel { get; set; }
    public int ApplicationCount { get; set; }
    public int PriceCount { get; set; }

    // Any subscription ever, of any status: the interval is locked once there is one.
    public bool HasSubscriptions { get; set; }

    // For the switch-off warning.
    public int CurrentSubscriptionCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Sent back on save so a save from an out-of-date copy is refused.
    public uint Version { get; set; }
}

/// <summary>A plan's basics. A plan is created as a draft; it goes on sale only when published.</summary>
public sealed class SavePlanRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public BillingInterval Interval { get; set; }
    public int TrialDays { get; set; }
    public bool IsPublic { get; set; }

    // Per seat or bundle, for the whole plan. Locked once the plan is published.
    public SeatBillingModel SeatBillingModel { get; set; }

    // Optional. Stored in capitals. Left out, the code is made from the name. It cannot change once any organization has subscribed.
    public string? Code { get; set; }

    // The version the admin loaded (edit only). Left out, the save is not checked against other admins' changes.
    public uint? Version { get; set; }
}

public sealed class PlanNameTakenDto
{
    public bool Taken { get; set; }
}

public sealed class PlanCodeTakenDto
{
    public bool Taken { get; set; }
}

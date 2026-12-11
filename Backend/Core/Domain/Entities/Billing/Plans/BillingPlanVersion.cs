using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum BillingPlanVersionStatus
{
    Draft = 0,
    Published = 1,
    Retired = 2
}

public class BillingPlanVersion : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanId { get; set; }
    public BillingPlan Plan { get; set; } = null!;

    public int VersionNumber { get; set; }
    public BillingPlanVersionStatus Status { get; set; }
    public bool IsCurrent { get; set; }

    public int TrialDays { get; set; }
    /// <summary>Applies to the users feature of every application in the plan.</summary>
    public SeatBillingModel SeatBillingModel { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    /// <summary>When a background job publishes this draft. Set together with PublishScheduledBy.</summary>
    public DateTime? PublishScheduledAt { get; set; }
    /// <summary>The admin who scheduled it; emailed if the scheduled publish fails.</summary>
    public Guid? PublishScheduledBy { get; set; }
    /// <summary>Why the last scheduled publish failed; cleared when the plan is published or scheduled again.</summary>
    public string? PublishFailedReason { get; set; }
    public Guid? ReplacedVersionId { get; set; }
    public BillingPlanVersion? ReplacedVersion { get; set; }

    public List<BillingPlanApplication> Applications { get; set; } = [];
    public List<BillingPlanPrice> Prices { get; set; } = [];

    public uint Version { get; set; }
}

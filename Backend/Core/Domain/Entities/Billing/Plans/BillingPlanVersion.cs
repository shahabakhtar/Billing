using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum SeatBillingModel
{
    PerSeat = 0,
    SeatBundle = 1
}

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

    public SeatBillingModel SeatBillingModel { get; set; }
    public int IncludedSeats { get; set; }
    public int MinimumSeats { get; set; }
    public int? AdditionalSeats { get; set; }
    public int TrialDays { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? ReplacedVersionId { get; set; }
    public BillingPlanVersion? ReplacedVersion { get; set; }

    public List<BillingPlanFeature> Features { get; set; } = [];
    public List<BillingPlanPrice> Prices { get; set; } = [];
    public List<BillingPlanPresentation> Presentations { get; set; } = [];

    public byte[] RowVersion { get; set; } = [];
}

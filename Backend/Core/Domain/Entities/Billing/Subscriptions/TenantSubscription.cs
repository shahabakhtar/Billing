using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum SubscriptionStatus
{
    /// <summary>In its trial. The First invoice is due on the trial end date; paying ends the trial that day and starts the cycle.</summary>
    Trialing = 0,
    /// <summary>Waiting for the first payment, with no access: a new plan or a restart.</summary>
    Pending = 1,
    /// <summary>Paid for the current cycle.</summary>
    Active = 2,
    /// <summary>A renewal invoice is issued and not yet due. Unpaid, but access continues.</summary>
    Grace = 3,
    /// <summary>A renewal not paid after its grace period, with no access. Kept for later and not used yet.</summary>
    Unpaid = 4,
    /// <summary>Over for good, for the reason in <see cref="SubscriptionCancellationReason"/>. Never current again; data is kept.</summary>
    Cancelled = 5
}

public enum SubscriptionCancellationReason
{
    NotPaid = 0,
    PlanChanged = 1,
    StoppedByAdmin = 2,
    PlanDoesNotFit = 3,
    PlanUnavailable = 4,
    GatewayNotAvailable = 5,
}

public class TenantSubscription : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }

    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion BillingPlanVersion { get; set; } = null!;

    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice BillingPlanPrice { get; set; } = null!;

    /// <summary>The country the price was taken for.</summary>
    public string CountryCode { get; set; } = string.Empty;
    public Country Country { get; set; } = null!;

    public bool IsCurrent { get; set; }
    public SubscriptionStatus Status { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }

    public DateOnly CurrentPeriodStart { get; set; }
    public DateOnly CurrentPeriodEnd { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    /// <summary>Set exactly when the status is Cancelled.</summary>
    public SubscriptionCancellationReason? CancellationReason { get; set; }
    public string? StatusReason { get; set; }
    public string? ExternalCustomerId { get; set; }
    public string? ExternalSubscriptionId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<TenantFeatureAdjustment> FeatureAdjustments { get; set; } = [];
    public SubscriptionPlanPrice? PlanPrice { get; set; }
    public List<SubscriptionPlanApplication> PlanApplications { get; set; } = [];
    public List<BillingInvoice> Invoices { get; set; } = [];

    public uint Version { get; set; }
}

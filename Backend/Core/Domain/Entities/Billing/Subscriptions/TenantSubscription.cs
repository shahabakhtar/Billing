using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum SubscriptionStatus
{
    /// <summary>In its trial. The First invoice is due on the trial end date; paying ends the trial that day and starts the cycle.</summary>
    Trialing = 0,
    /// <summary>Paid for the current cycle.</summary>
    Active = 1,
    /// <summary>The renewal invoice's due date passed unpaid. Still payable until the interval ends; paying restarts the cycle on the payment date.</summary>
    PastDue = 2,
    /// <summary>The interval ended unpaid. Never current again; the system issues no new invoice, and data is kept.</summary>
    Canceled = 3,
    /// <summary>Replaced by a plan change. Never renewed or current again; its open invoices are Cancelled.</summary>
    Superseded = 4,
    /// <summary>A new plan (plan change, or a trial ended unpaid) whose invoice is not paid yet. Payable until the interval ends, then Canceled.</summary>
    Pending = 5,
    /// <summary>A renewal invoice is issued and within its 7-day due period. Still active; paying returns it to Active.</summary>
    Grace = 6,
    /// <summary>The interval completed and the next subscription continues it (linked through ReplacedSubscriptionId). Never current again.</summary>
    Renewed = 7,
    /// <summary>Stopped by an admin action, such as switching its plan off while an invoice was unpaid. Never current again; data is kept.</summary>
    Suspended = 8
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
    public DateTime? CanceledAt { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public string? StatusReason { get; set; }
    /// <summary>Set when the plan is switched off while this subscription is paid: it runs to its cycle end and is not renewed.</summary>
    public DateTime? RenewalStoppedAt { get; set; }
    public string? RenewalStoppedReason { get; set; }

    public Guid? ReplacedSubscriptionId { get; set; }
    public TenantSubscription? ReplacedSubscription { get; set; }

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

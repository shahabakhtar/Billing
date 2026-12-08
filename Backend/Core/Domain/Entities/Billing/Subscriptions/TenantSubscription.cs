using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum SubscriptionStatus
{
    Trialing = 0,
    Active = 1,
    PastDue = 2,
    Canceled = 3,
    Superseded = 4,
    Pending = 5
}

public class TenantSubscription : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }

    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion BillingPlanVersion { get; set; } = null!;

    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice BillingPlanPrice { get; set; } = null!;

    public Guid? BillingCountryId { get; set; }
    public BillingCountry? BillingCountry { get; set; }

    public bool IsCurrent { get; set; }
    public SubscriptionStatus Status { get; set; }
    public int BilledSeats { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }

    public DateTime CurrentPeriodStart { get; set; }
    public DateTime CurrentPeriodEnd { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public DateTime? CanceledAt { get; set; }
    public bool CancelAtPeriodEnd { get; set; }

    public Guid? ReplacedSubscriptionId { get; set; }
    public TenantSubscription? ReplacedSubscription { get; set; }

    public string? ExternalCustomerId { get; set; }
    public string? ExternalSubscriptionId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<TenantFeatureAdjustment> FeatureAdjustments { get; set; } = [];
    public List<BillingInvoice> Invoices { get; set; } = [];

    public uint Version { get; set; }
}

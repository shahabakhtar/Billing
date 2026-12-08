using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum SubscriptionChangeType
{
    Upgrade = 0,
    DowngradeScheduled = 1
}

public enum SubscriptionChangeStatus
{
    PendingPayment = 0,
    Completed = 1,
    Failed = 2,
    Canceled = 3
}

public class TenantSubscriptionChange : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid FromSubscriptionId { get; set; }
    public Guid? ToSubscriptionId { get; set; }
    public Guid TargetPlanVersionId { get; set; }
    public Guid TargetPlanPriceId { get; set; }

    public SubscriptionChangeType ChangeType { get; set; }
    public SubscriptionChangeStatus Status { get; set; }

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public int RemainingDays { get; set; }
    public int TotalPeriodDays { get; set; }

    public decimal CurrentPlanPriceSnapshot { get; set; }
    public decimal NewPlanPriceSnapshot { get; set; }
    public decimal UnusedCredit { get; set; }
    public decimal NewPlanProratedAmount { get; set; }
    public decimal AmountPayable { get; set; }
    public Currency Currency { get; set; }

    public Guid? BillingInvoiceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public uint Version { get; set; }
}

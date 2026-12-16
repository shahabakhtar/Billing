using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Audit record of one plan change. The change is immediate: the old subscription is Cancelled and the new one starts Pending.</summary>
public class TenantSubscriptionChange : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Null for a restart: there is no subscription to change from.</summary>
    public Guid? FromSubscriptionId { get; set; }
    public Guid ToSubscriptionId { get; set; }
    public Guid TargetPlanVersionId { get; set; }
    public Guid TargetPlanPriceId { get; set; }
    public Guid? BillingInvoiceId { get; set; }

    /// <summary>Unused paid days of the old subscription; on the new invoice when smaller than it, otherwise recorded as a customer balance.</summary>
    public decimal CreditAmount { get; set; }
    public Currency Currency { get; set; }

    public bool ChangedByAdmin { get; set; }
    public Guid? ChangedBy { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}

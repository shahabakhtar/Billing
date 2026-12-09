using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Money we owe an organization, e.g. plan-change credit larger than the new invoice. Recorded only; how it is used is decided later.</summary>
public class CustomerBalanceEntry : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public Guid? TenantSubscriptionChangeId { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class InvoiceDueDateExtension : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    /// <summary>Unique per subscription, so reissuing an invoice for the same period cannot extend it again.</summary>
    public DateOnly PeriodStart { get; set; }
    public DateOnly OldDueOn { get; set; }
    public DateOnly NewDueOn { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid ExtendedBy { get; set; }
    public DateTime ExtendedAt { get; set; }
}

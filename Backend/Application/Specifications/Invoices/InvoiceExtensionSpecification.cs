using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class InvoiceExtensionSpecification : BaseSpecification<InvoiceDueDateExtension>
{
    public Guid? TenantSubscriptionId { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public Guid? BillingInvoiceId { get; set; }

    public override IQueryable<InvoiceDueDateExtension> ApplyFilters(IQueryable<InvoiceDueDateExtension> query)
    {
        if (TenantSubscriptionId != null)
            query = query.Where(extension => extension.TenantSubscriptionId == TenantSubscriptionId);
        if (PeriodStart != null)
            query = query.Where(extension => extension.PeriodStart == PeriodStart);
        if (BillingInvoiceId != null)
            query = query.Where(extension => extension.BillingInvoiceId == BillingInvoiceId);
        return query;
    }

    public override IQueryable<InvoiceDueDateExtension> ApplySorting(IQueryable<InvoiceDueDateExtension> query)
        => query.OrderByDescending(extension => extension.ExtendedAt);
}

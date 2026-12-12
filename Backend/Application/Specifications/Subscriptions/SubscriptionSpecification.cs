using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class SubscriptionSpecification : BaseSpecification<TenantSubscription>
{
    public Guid? PlanId { get; set; }
    public List<Guid>? PlanIds { get; set; }
    public bool? IsCurrent { get; set; }
    public IReadOnlyCollection<Guid>? TenantIds { get; set; }
    public bool NewestFirst { get; set; }

    // Loads only the unpaid invoices: Open, Overdue and PartiallyPaid.
    public bool IncludeUnpaidInvoices { get; set; }

    public override IQueryable<TenantSubscription> ApplyIncludes(IQueryable<TenantSubscription> query)
        => IncludeUnpaidInvoices
            ? query.Include(subscription => subscription.Invoices.Where(invoice =>
                invoice.Status == InvoiceStatus.Open || invoice.Status == InvoiceStatus.Overdue || invoice.Status == InvoiceStatus.PartiallyPaid))
            : query;

    public override IQueryable<TenantSubscription> ApplyFilters(IQueryable<TenantSubscription> query)
    {
        if (PlanId != null)
            query = query.Where(subscription => subscription.BillingPlanVersion.BillingPlanId == PlanId);
        if (PlanIds != null)
            query = query.Where(subscription => PlanIds.Contains(subscription.BillingPlanVersion.BillingPlanId));
        if (IsCurrent != null)
            query = query.Where(subscription => subscription.IsCurrent == IsCurrent);
        if (TenantIds != null)
            query = query.Where(subscription => TenantIds.Contains(subscription.TenantId));
        return query;
    }

    public override IQueryable<TenantSubscription> ApplySorting(IQueryable<TenantSubscription> query)
        => NewestFirst ? query.OrderByDescending(subscription => subscription.StartedAt).ThenBy(subscription => subscription.Id) : query;
}

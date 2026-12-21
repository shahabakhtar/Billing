using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class SubscriptionSpecification : BaseSpecification<TenantSubscription>
{
    public Guid? Id { get; set; }
    public Guid? PlanId { get; set; }
    public List<Guid>? PlanIds { get; set; }
    public bool? IsCurrent { get; set; }
    public IReadOnlyCollection<Guid>? TenantIds { get; set; }
    public bool NewestFirst { get; set; }
    public List<SubscriptionStatus>? Statuses { get; set; }
    public List<Guid>? RegionIds { get; set; }
    // The subscription's own copy of the plan, its price, and its extras.
    public bool IncludePlanCopy { get; set; }

    public bool FiltersOrganizations => Statuses != null || PlanIds != null || RegionIds != null;

    // Loads only the unpaid invoices: Open, Overdue and PartiallyPaid.
    public bool IncludeUnpaidInvoices { get; set; }
    public bool IncludeExtras { get; set; }
    // Has a First, Renewal, PlanChange or Extras invoice that is past its due date by this date and is not expired yet.
    public DateOnly? InvoiceToMoveOn { get; set; }
    // Paid (Active) and its period has ended by this date, so it is time to renew it.
    public DateOnly? RenewOn { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindEnumList<SubscriptionStatus>(filters, "status", "Status", values => Statuses = values);
        BindGuidList(filters, "planId", "PlanId", values => PlanIds = values);
        BindGuidList(filters, "regionId", "RegionId", values => RegionIds = values);
    }

    public override IQueryable<TenantSubscription> ApplyIncludes(IQueryable<TenantSubscription> query)
    {
        if (IncludeUnpaidInvoices)
            query = query.Include(subscription => subscription.Invoices.Where(invoice =>
                invoice.Status == InvoiceStatus.Open || invoice.Status == InvoiceStatus.Overdue || invoice.Status == InvoiceStatus.PartiallyPaid));
        if (IncludeExtras)
            query = query.Include(subscription => subscription.FeatureAdjustments);
        if (IncludePlanCopy)
            query = query
                .Include(subscription => subscription.BillingPlanVersion).ThenInclude(version => version.Plan)
                .Include(subscription => subscription.PlanPrice).ThenInclude(price => price!.Region)
                .Include(subscription => subscription.PlanPrice).ThenInclude(price => price!.Gateway)
                .Include(subscription => subscription.PlanPrice).ThenInclude(price => price!.FeatureExtras)
                .Include(subscription => subscription.PlanApplications).ThenInclude(application => application.Application)
                .Include(subscription => subscription.PlanApplications).ThenInclude(application => application.Features).ThenInclude(feature => feature.ApplicationFeature)
                .Include(subscription => subscription.FeatureAdjustments).ThenInclude(adjustment => adjustment.ApplicationFeature).ThenInclude(feature => feature.Application);
        return query;
    }

    public override IQueryable<TenantSubscription> ApplyFilters(IQueryable<TenantSubscription> query)
    {
        if (Id != null)
            query = query.Where(subscription => subscription.Id == Id);
        if (PlanId != null)
            query = query.Where(subscription => subscription.BillingPlanVersion.BillingPlanId == PlanId);
        if (PlanIds != null)
            query = query.Where(subscription => PlanIds.Contains(subscription.BillingPlanVersion.BillingPlanId));
        if (IsCurrent != null)
            query = query.Where(subscription => subscription.IsCurrent == IsCurrent);
        if (TenantIds != null)
            query = query.Where(subscription => TenantIds.Contains(subscription.TenantId));
        if (Statuses != null)
            query = query.Where(subscription => Statuses.Contains(subscription.Status));
        if (InvoiceToMoveOn is { } today)
        {
            query = query.Where(subscription => subscription.Invoices.Any(invoice =>
                (invoice.Kind == InvoiceKind.First || invoice.Kind == InvoiceKind.Renewal || invoice.Kind == InvoiceKind.PlanChange || invoice.Kind == InvoiceKind.Extras)
                && (invoice.Status == InvoiceStatus.Open || invoice.Status == InvoiceStatus.Overdue)
                && invoice.DueOn < today));
        }
        if (RenewOn is { } renewOn)
            query = query.Where(subscription => subscription.Status == SubscriptionStatus.Active && subscription.CurrentPeriodEnd <= renewOn);
        if (RegionIds != null)
            query = query.Where(subscription => subscription.PlanPrice != null
                ? RegionIds.Contains(subscription.PlanPrice.BillingRegionId)
                : RegionIds.Contains(subscription.BillingPlanPrice.BillingRegionId));
        return query;
    }

    public override IQueryable<TenantSubscription> ApplySorting(IQueryable<TenantSubscription> query)
        => NewestFirst ? query.OrderByDescending(subscription => subscription.StartedAt).ThenBy(subscription => subscription.Id) : query;
}

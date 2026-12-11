using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class PlanSpecification : BaseSpecification<BillingPlan>
{
    public Guid? Id { get; set; }
    public bool? IsActive { get; set; }
    public bool? IsPublic { get; set; }
    public BillingInterval? Interval { get; set; }

    // The status of the plan's current version: Draft or Published.
    public BillingPlanVersionStatus? Status { get; set; }
    public string? SearchTerm { get; set; }

    /// <summary>createdAt or name. Anything else keeps creation order.</summary>
    public string SortBy { get; set; } = "";
    public bool SortDescending { get; set; }

    // The current version with its applications and features (with their names).
    public bool IncludeApplications { get; set; }

    // The current version with every price, its region, gateway and extras.
    public bool IncludePrices { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindBool(filters, "isActive", "IsActive", value => IsActive = value);
        BindBool(filters, "isPublic", "IsPublic", value => IsPublic = value);
        BindEnum<BillingInterval>(filters, "interval", "Interval", value => Interval = value);
        BindEnum<BillingPlanVersionStatus>(filters, "status", "Status", value => Status = value);
    }

    public override IQueryable<BillingPlan> ApplyIncludes(IQueryable<BillingPlan> query)
    {
        if (IncludeApplications)
            query = query
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Applications)
                        .ThenInclude(planApplication => planApplication.Application)
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Applications)
                        .ThenInclude(planApplication => planApplication.Features)
                            .ThenInclude(feature => feature.ApplicationFeature);
        if (IncludePrices)
            query = query
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices)
                        .ThenInclude(price => price.FeatureExtras)
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices)
                        .ThenInclude(price => price.Region)
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices)
                        .ThenInclude(price => price.Gateway);
        return query;
    }

    public override IQueryable<BillingPlan> ApplyFilters(IQueryable<BillingPlan> query)
    {
        if (Id != null)
            query = query.Where(plan => plan.Id == Id);
        if (IsActive != null)
            query = query.Where(plan => plan.IsActive == IsActive);
        if (IsPublic != null)
            query = query.Where(plan => plan.IsPublic == IsPublic);
        if (Interval != null)
            query = query.Where(plan => plan.Interval == Interval);
        if (Status != null)
            query = query.Where(plan => plan.Versions.Any(version => version.IsCurrent && version.Status == Status));
        return query;
    }

    public override IQueryable<BillingPlan> ApplySearch(IQueryable<BillingPlan> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(plan => plan.Name.ToLower().Contains(term) || plan.Code.ToLower().Contains(term));
    }

    public override IQueryable<BillingPlan> ApplySorting(IQueryable<BillingPlan> query)
        => SortBy.Trim().ToLowerInvariant() switch
        {
            "name" => (SortDescending ? query.OrderByDescending(plan => plan.Name) : query.OrderBy(plan => plan.Name))
                .ThenBy(plan => plan.CreatedAt),
            _ => (SortDescending ? query.OrderByDescending(plan => plan.CreatedAt) : query.OrderBy(plan => plan.CreatedAt))
                .ThenBy(plan => plan.Name)
        };
}

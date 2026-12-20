using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class PlanSpecification : BaseSpecification<BillingPlan>
{
    public Guid? Id { get; set; }
    public bool? IsActive { get; set; }
    public bool? IsPublic { get; set; }
    public List<BillingInterval>? Intervals { get; set; }
    public List<SeatBillingModel>? SeatBillingModels { get; set; }
    // Whether the current version has trial days.
    public bool? HasTrial { get; set; }
    // The status of the plan's current version: Draft or Published.
    public List<BillingPlanVersionStatus>? Statuses { get; set; }
    // Active and Inactive are published plans on or off sale; NotOnSale is a draft.
    public List<PlanSale>? Sales { get; set; }
    public string? SearchTerm { get; set; }
    // Search also matches the names of the applications in the current version.
    public bool SearchApplicationNames { get; set; }

    /// <summary>createdAt or name. Anything else keeps creation order.</summary>
    public string SortBy { get; set; } = "";
    public bool SortDescending { get; set; }

    // The current version with its applications and features (with their names).
    public bool IncludeApplications { get; set; }

    // The current version with every price, its region, gateway and extras.
    public bool IncludePrices { get; set; }
    // The current version with only its active Cash prices in this region, with their gateway and extras.
    public Guid? IncludeCashPriceInRegionId { get; set; }
    // On sale (published and active) with an active Cash price in this region, its gateway enabled there.
    public Guid? CashPriceRegionId { get; set; }
    // The current version with only its active prices (any gateway) in this region, with their region, gateway and extras.
    public Guid? IncludeActivePricesInRegionId { get; set; }
    // On sale with any active gateway price in this region, its gateway enabled there.
    public Guid? AnyPriceRegionId { get; set; }
    public bool? IsUnrestricted { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindBool(filters, "isActive", "IsActive", value => IsActive = value);
        BindBool(filters, "isPublic", "IsPublic", value => IsPublic = value);
        BindEnumList<BillingInterval>(filters, "interval", "Interval", values => Intervals = values);
        BindEnumList<SeatBillingModel>(filters, "seatBillingModel", "SeatBillingModel", values => SeatBillingModels = values);
        BindBool(filters, "hasTrial", "HasTrial", value => HasTrial = value);
        BindEnumList<BillingPlanVersionStatus>(filters, "status", "Status", values => Statuses = values);
        BindEnumList<PlanSale>(filters, "sale", "Sale", values => Sales = values);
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
        if (IncludeCashPriceInRegionId is { } regionId)
            query = query
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices.Where(price => price.IsActive && price.BillingRegionId == regionId && price.Gateway.IsCash))
                        .ThenInclude(price => price.FeatureExtras)
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices.Where(price => price.IsActive && price.BillingRegionId == regionId && price.Gateway.IsCash))
                        .ThenInclude(price => price.Gateway);
        if (IncludeActivePricesInRegionId is { } anyRegionId)
            query = query
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices.Where(price => price.IsActive && price.BillingRegionId == anyRegionId))
                        .ThenInclude(price => price.FeatureExtras)
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices.Where(price => price.IsActive && price.BillingRegionId == anyRegionId))
                        .ThenInclude(price => price.Region)
                .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                    .ThenInclude(version => version.Prices.Where(price => price.IsActive && price.BillingRegionId == anyRegionId))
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
        if (IsUnrestricted != null)
            query = query.Where(plan => plan.IsUnrestricted == IsUnrestricted);
        if (CashPriceRegionId != null)
            query = query.Where(plan => plan.IsActive && plan.Versions.Any(version => version.IsCurrent
                && version.Status == BillingPlanVersionStatus.Published
                && version.Prices.Any(price => price.IsActive && price.BillingRegionId == CashPriceRegionId
                    && price.Gateway.IsCash && price.Gateway.IsActive
                    && price.Region.Gateways.Any(link => link.BillingGatewayId == price.BillingGatewayId && link.IsEnabled))));
        if (AnyPriceRegionId != null)
            query = query.Where(plan => plan.IsActive && plan.Versions.Any(version => version.IsCurrent
                && version.Status == BillingPlanVersionStatus.Published
                && version.Prices.Any(price => price.IsActive && price.BillingRegionId == AnyPriceRegionId
                    && price.Gateway.IsActive
                    && price.Region.Gateways.Any(link => link.BillingGatewayId == price.BillingGatewayId && link.IsEnabled))));
        if (Intervals != null)
            query = query.Where(plan => Intervals.Contains(plan.Interval));
        if (SeatBillingModels != null)
            query = query.Where(plan => plan.Versions.Any(version => version.IsCurrent && SeatBillingModels.Contains(version.SeatBillingModel)));
        if (HasTrial != null)
            query = query.Where(plan => plan.Versions.Any(version => version.IsCurrent && (version.TrialDays > 0) == HasTrial));
        if (Statuses != null)
            query = query.Where(plan => plan.Versions.Any(version => version.IsCurrent && Statuses.Contains(version.Status)));
        if (Sales != null)
        {
            var active = Sales.Contains(PlanSale.Active);
            var inactive = Sales.Contains(PlanSale.Inactive);
            var notOnSale = Sales.Contains(PlanSale.NotOnSale);
            query = query.Where(plan => plan.Versions.Any(version => version.IsCurrent
                && (version.Status == BillingPlanVersionStatus.Published
                    ? (plan.IsActive ? active : inactive)
                    : notOnSale)));
        }
        return query;
    }

    public override IQueryable<BillingPlan> ApplySearch(IQueryable<BillingPlan> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(plan => plan.Name.ToLower().Contains(term) || plan.Code.ToLower().Contains(term)
            || (SearchApplicationNames && plan.Versions.Any(version => version.IsCurrent
                && version.Applications.Any(application => application.Application.Name.ToLower().Contains(term)))));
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


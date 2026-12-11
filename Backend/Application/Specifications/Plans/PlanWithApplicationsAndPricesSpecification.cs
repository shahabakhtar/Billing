using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

/// <summary>
/// One plan with its current version's applications and features (with their names) and every price with its region,
/// gateway and extras. Read-only by default; set AsNoTracking to false to edit what it returns.
/// </summary>
public sealed class PlanWithApplicationsAndPricesSpecification : BaseSpecification<BillingPlan>
{
    private readonly Guid _planId;

    public PlanWithApplicationsAndPricesSpecification(Guid planId)
    {
        _planId = planId;
    }

    public override IQueryable<BillingPlan> ApplyIncludes(IQueryable<BillingPlan> query)
        => query
            .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                .ThenInclude(version => version.Applications)
                    .ThenInclude(planApplication => planApplication.Application)
            .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                .ThenInclude(version => version.Applications)
                    .ThenInclude(planApplication => planApplication.Features)
                        .ThenInclude(feature => feature.ApplicationFeature)
            .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                .ThenInclude(version => version.Prices)
                    .ThenInclude(price => price.FeatureExtras)
            .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                .ThenInclude(version => version.Prices)
                    .ThenInclude(price => price.Region)
            .Include(plan => plan.Versions.Where(version => version.IsCurrent))
                .ThenInclude(version => version.Prices)
                    .ThenInclude(price => price.Gateway);

    public override IQueryable<BillingPlan> ApplyFilters(IQueryable<BillingPlan> query)
        => query.Where(plan => plan.Id == _planId);
}

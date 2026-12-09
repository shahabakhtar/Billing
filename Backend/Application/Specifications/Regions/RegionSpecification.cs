using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class RegionSpecification : BaseSpecification<BillingRegion>
{
    public Guid? Id { get; set; }
    public bool? IsActive { get; set; }
    public string? SearchTerm { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindBool(filters, "isActive", "IsActive", value => IsActive = value);
    }

    public override IQueryable<BillingRegion> ApplyFilters(IQueryable<BillingRegion> query)
    {
        if (Id != null)
            query = query.Where(region => region.Id == Id);
        if (IsActive != null)
            query = query.Where(region => region.IsActive == IsActive);
        return query;
    }

    public override IQueryable<BillingRegion> ApplySearch(IQueryable<BillingRegion> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(region => region.Name.ToLower().Contains(term) || region.Code.ToLower().Contains(term));
    }

    public override IQueryable<BillingRegion> ApplySorting(IQueryable<BillingRegion> query)
        => query.OrderBy(region => region.SortOrder).ThenBy(region => region.Name);
}

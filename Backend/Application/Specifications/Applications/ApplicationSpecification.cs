using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Specifications;

public sealed class ApplicationSpecification : BaseSpecification<ProductApplication>
{
    public bool? IsActive { get; set; }
    public string? SearchTerm { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindBool(filters, "isActive", "IsActive", value => IsActive = value);
    }

    public override IQueryable<ProductApplication> ApplyFilters(IQueryable<ProductApplication> query)
        => IsActive == null ? query : query.Where(application => application.IsActive == IsActive);

    public override IQueryable<ProductApplication> ApplySearch(IQueryable<ProductApplication> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(application => application.Name.ToLower().Contains(term) || application.Code.ToLower().Contains(term));
    }

    public override IQueryable<ProductApplication> ApplySorting(IQueryable<ProductApplication> query)
        => query.OrderBy(application => application.SortOrder).ThenBy(application => application.Name);
}

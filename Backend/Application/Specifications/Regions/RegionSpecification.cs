using System.Linq.Expressions;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class RegionSpecification : BaseSpecification<BillingRegion>
{
    public Guid? Id { get; set; }
    public bool? IsActive { get; set; }
    public string? SearchTerm { get; set; }

    /// <summary>createdAt, name, currency, or status. Anything else keeps creation order.</summary>
    public string SortBy { get; set; } = "";
    public bool SortDescending { get; set; }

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
        // A country finds the region it is in: searching "Qatar" or "QA" lists Gulf.
        return query.Where(region => region.Name.ToLower().Contains(term)
            || region.Code.ToLower().Contains(term)
            || region.Countries.Any(mapping => mapping.Country.Name.ToLower().Contains(term) || mapping.CountryCode.ToLower() == term));
    }

    public override IQueryable<BillingRegion> ApplySorting(IQueryable<BillingRegion> query)
    {
        // Currency is stored as its ISO number, so ordering the column would not follow the code the list shows.
        var ordered = SortBy.Trim().ToLowerInvariant() switch
        {
            "name" => SortDescending ? query.OrderByDescending(region => region.Name) : query.OrderBy(region => region.Name),
            "currency" => SortDescending ? query.OrderByDescending(CurrencyCode) : query.OrderBy(CurrencyCode),
            // Ascending starts with Active. A bool orders false first, so Active is the descending value.
            "status" => SortDescending ? query.OrderBy(region => region.IsActive) : query.OrderByDescending(region => region.IsActive),
            _ => SortDescending ? query.OrderByDescending(region => region.CreatedAt) : query.OrderBy(region => region.CreatedAt)
        };

        return SortBy.Trim().Equals("name", StringComparison.OrdinalIgnoreCase)
            ? ordered.ThenBy(region => region.CreatedAt)
            : ordered.ThenBy(region => region.Name);
    }

    private static readonly Expression<Func<BillingRegion, string>> CurrencyCode = BuildCurrencyCode();

    private static Expression<Func<BillingRegion, string>> BuildCurrencyCode()
    {
        var region = Expression.Parameter(typeof(BillingRegion), "region");
        var currency = Expression.Property(region, nameof(BillingRegion.Currency));
        Expression body = Expression.Constant(string.Empty);
        foreach (var value in Enum.GetValues<Currency>())
        {
            body = Expression.Condition(
                Expression.Equal(currency, Expression.Constant(value)),
                Expression.Constant(value.ToString()),
                body);
        }

        return Expression.Lambda<Func<BillingRegion, string>>(body, region);
    }
}

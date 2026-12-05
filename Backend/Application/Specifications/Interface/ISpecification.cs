namespace Billing.Application.Specifications.Interface;

public interface ISpecification<T>
{
    bool AsNoTracking { get; }
    bool IgnoreQueryFilters { get; }
    bool IncludeSoftDeleted { get; }

    IQueryable<T> BuildQuery(IQueryable<T> query);
    IQueryable<T> ApplyBaseFilters(IQueryable<T> query);
    IQueryable<T> ApplyFilters(IQueryable<T> query);
    IQueryable<T> ApplySearch(IQueryable<T> query);
    IQueryable<T> ApplySorting(IQueryable<T> query);
    IQueryable<T> ApplyPaging(IQueryable<T> query);

    void BindFilters(Dictionary<string, object>? filters);
}

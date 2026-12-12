using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class OrganizationSpecification : BaseSpecification<Organization>
{
    public IReadOnlyCollection<Guid>? Ids { get; set; }
    public string? SearchTerm { get; set; }

    public override IQueryable<Organization> ApplyFilters(IQueryable<Organization> query)
        => Ids == null ? query : query.Where(organization => Ids.Contains(organization.Id));

    public override IQueryable<Organization> ApplySearch(IQueryable<Organization> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(organization => organization.Name.ToLower().Contains(term));
    }
}

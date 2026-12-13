using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class OrganizationSpecification : BaseSpecification<Organization>
{
    public IReadOnlyCollection<Guid>? Ids { get; set; }
    public string? SearchTerm { get; set; }
    // The slug itself and its numbered forms ("acme", "acme-2", …), to find the first free one.
    public string? SlugFamily { get; set; }

    public override IQueryable<Organization> ApplyFilters(IQueryable<Organization> query)
    {
        if (Ids != null)
            query = query.Where(organization => Ids.Contains(organization.Id));
        if (!string.IsNullOrEmpty(SlugFamily))
        {
            var numbered = SlugFamily + "-";
            query = query.Where(organization => organization.Slug == SlugFamily || organization.Slug.StartsWith(numbered));
        }
        return query;
    }

    public override IQueryable<Organization> ApplySearch(IQueryable<Organization> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(organization => organization.Name.ToLower().Contains(term));
    }
}

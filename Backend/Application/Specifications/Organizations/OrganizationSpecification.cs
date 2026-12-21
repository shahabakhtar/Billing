using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class OrganizationSpecification : BaseSpecification<Organization>
{
    public Guid? Id { get; set; }
    public IReadOnlyCollection<Guid>? Ids { get; set; }
    public Guid? OwnerUserId { get; set; }
    // The organization's id in Company Suits.
    public string? SuitesOrganizationId { get; set; }
    public IReadOnlyCollection<string>? SuitesOrganizationIds { get; set; }
    // Matches the name, the slug or the owner's email.
    public string? SearchTerm { get; set; }
    // The slug itself and its numbered forms ("acme", "acme-2", …), to find the first free one.
    public string? SlugFamily { get; set; }
    public string SortBy { get; set; } = "";
    public bool SortDescending { get; set; }
    public bool IncludeDetails { get; set; }
    // Only the links to the products, without the rest of IncludeDetails.
    public bool IncludeApplications { get; set; }

    public override IQueryable<Organization> ApplyIncludes(IQueryable<Organization> query)
        => IncludeDetails
            ? query
                .Include(organization => organization.Detail).ThenInclude(detail => detail!.OwnerUser)
                .Include(organization => organization.Detail).ThenInclude(detail => detail!.Country)
                .Include(organization => organization.Detail).ThenInclude(detail => detail!.Address)
                .Include(organization => organization.Settings)
                .Include(organization => organization.Applications)
            : IncludeApplications ? query.Include(organization => organization.Applications) : query;

    public override IQueryable<Organization> ApplyFilters(IQueryable<Organization> query)
    {
        if (Id != null)
            query = query.Where(organization => organization.Id == Id);
        if (Ids != null)
            query = query.Where(organization => Ids.Contains(organization.Id));
        if (OwnerUserId != null)
            query = query.Where(organization => organization.Detail != null && organization.Detail.OwnerUserId == OwnerUserId);
        if (SuitesOrganizationId != null)
            query = query.Where(organization => organization.Applications.Any(link =>
                link.ApplicationId == Applications.SuitesId && link.ExternalOrganizationId == SuitesOrganizationId));
        if (SuitesOrganizationIds != null)
            query = query.Where(organization => organization.Applications.Any(link =>
                link.ApplicationId == Applications.SuitesId && SuitesOrganizationIds.Contains(link.ExternalOrganizationId)));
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
        return query.Where(organization =>
            organization.Name.ToLower().Contains(term)
            || organization.Slug.Contains(term)
            || (organization.Detail != null && organization.Detail.OwnerUser != null && organization.Detail.OwnerUser.Email.ToLower().Contains(term)));
    }

    public override IQueryable<Organization> ApplySorting(IQueryable<Organization> query)
        => SortBy.Trim().ToLowerInvariant() switch
        {
            "name" => (SortDescending ? query.OrderByDescending(organization => organization.Name) : query.OrderBy(organization => organization.Name))
                .ThenBy(organization => organization.Id),
            "createdat" => (SortDescending ? query.OrderByDescending(organization => organization.CreatedAt) : query.OrderBy(organization => organization.CreatedAt))
                .ThenBy(organization => organization.Id),
            _ => query.OrderByDescending(organization => organization.CreatedAt).ThenBy(organization => organization.Id)
        };
}

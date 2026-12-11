using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class OrganizationSpecification : BaseSpecification<Organization>
{
    public IReadOnlyCollection<Guid>? Ids { get; set; }

    public override IQueryable<Organization> ApplyFilters(IQueryable<Organization> query)
        => Ids == null ? query : query.Where(organization => Ids.Contains(organization.Id));
}

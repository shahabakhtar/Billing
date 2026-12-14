using Billing.Core.Domain.Entities.Files;

namespace Billing.Application.Specifications;

public sealed class AppFileSpecification : BaseSpecification<AppFile>
{
    public Guid? Id { get; set; }
    public Guid? OrganizationId { get; set; }

    public override IQueryable<AppFile> ApplyFilters(IQueryable<AppFile> query)
    {
        if (Id != null)
            query = query.Where(file => file.Id == Id);
        if (OrganizationId != null)
            query = query.Where(file => file.OrganizationId == OrganizationId);
        return query;
    }
}

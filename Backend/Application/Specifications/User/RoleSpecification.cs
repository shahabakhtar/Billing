using Billing.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class RoleSpecification : BaseSpecification<Role>
{
    public Guid? Id { get; set; }
    public Portal? Portal { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public bool? IsSuper { get; set; }
    public bool? HaveCustomPermissions { get; set; }
    public string? SearchTerm { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindEnum<Portal>(filters, "portal", "Portal", value => Portal = value);
        BindGuid(filters, "tenantId", "TenantId", value => TenantId = value);
        BindGuid(filters, "serviceId", "ServiceId", value => ServiceId = value);
        BindBool(filters, "isSuper", "IsSuper", value => IsSuper = value);
        BindBool(filters, "haveCustomPermissions", "HaveCustomPermissions", value => HaveCustomPermissions = value);
        if (TryTakeFilter(filters, "search", "SearchTerm", out var search))
            SearchTerm = search;
    }

    public override IQueryable<Role> ApplyIncludes(IQueryable<Role> query)
        => query.Include(role => role.RolePermissions);

    public override IQueryable<Role> ApplyFilters(IQueryable<Role> query)
    {
        if (Id != null)
            query = query.Where(role => role.Id == Id);
        if (Portal != null)
            query = query.Where(role => role.Portal == Portal);
        if (TenantId != null)
            query = query.Where(role => role.TenantId == TenantId);
        if (ServiceId != null)
            query = query.Where(role => role.ServiceId == ServiceId);
        if (IsSuper != null)
            query = query.Where(role => role.IsSuper == IsSuper);
        if (HaveCustomPermissions != null)
            query = query.Where(role => role.HaveCustomPermissions == HaveCustomPermissions);
        return query;
    }

    public override IQueryable<Role> ApplySearch(IQueryable<Role> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(role =>
            role.Name.ToLower().Contains(term)
            || role.Code.ToLower().Contains(term)
            || role.Description.ToLower().Contains(term));
    }

    public override IQueryable<Role> ApplySorting(IQueryable<Role> query)
        => query.OrderBy(role => role.Name);
}

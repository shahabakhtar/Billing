using Billing.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class RolePermissionSpecification : BaseSpecification<RolePermission>
{
    public Guid? RoleId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public string? PermissionName { get; set; }
    public bool IncludeSharedTenantRows { get; set; }

    public static RolePermissionSpecification ForRole(Guid roleId, Guid? tenantId) => new()
    {
        IgnoreQueryFilters = true,
        RoleId = roleId,
        TenantId = tenantId,
        IncludeSharedTenantRows = true
    };

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindGuid(filters, "roleId", "RoleId", value => RoleId = value);
        BindGuid(filters, "tenantId", "TenantId", value => TenantId = value);
        BindGuid(filters, "serviceId", "ServiceId", value => ServiceId = value);
        if (TryTakeFilter(filters, "permissionName", "PermissionName", out var name))
            PermissionName = name;
        BindBool(filters, "includeSharedTenantRows", "IncludeSharedTenantRows", value => IncludeSharedTenantRows = value);
    }

    public override IQueryable<RolePermission> ApplyIncludes(IQueryable<RolePermission> query)
        => query.Include(permission => permission.Permission).Include(permission => permission.Role);

    public override IQueryable<RolePermission> ApplyFilters(IQueryable<RolePermission> query)
    {
        if (RoleId != null)
            query = query.Where(permission => permission.RoleId == RoleId);
        if (IncludeSharedTenantRows)
            query = query.Where(permission => permission.TenantId == null || permission.TenantId == TenantId);
        else if (TenantId != null)
            query = query.Where(permission => permission.TenantId == TenantId);
        if (ServiceId != null)
            query = query.Where(permission => permission.ServiceId == ServiceId);
        if (!string.IsNullOrWhiteSpace(PermissionName))
            query = query.Where(permission => permission.PermissionName == PermissionName);
        return query;
    }

    public override IQueryable<RolePermission> ApplySorting(IQueryable<RolePermission> query)
        => query.OrderBy(permission => permission.PermissionName);
}

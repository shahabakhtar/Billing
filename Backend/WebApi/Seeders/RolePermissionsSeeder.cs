using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.WebApi.Seeders;

public static class RolePermissionsSeeder
{
    public static void SeedRolePermissions(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var applicationDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rolePermissions = Roles.SystemOwner.RolePermissions
            .Concat(Roles.ServiceOwner.RolePermissions)
            .ToArray();
        SeedRolePermissions(rolePermissions, applicationDbContext);
    }

    private static void SeedRolePermissions(RolePermission[] rolePermissions, AppDbContext context)
    {
        context.Database.Migrate();

        var existingRolePermissions = context.RolePermissions.IgnoreQueryFilters()
            .Select(rolePermission => new { rolePermission.PermissionName, rolePermission.RoleId })
            .ToList();

        var newRolePermissions = rolePermissions
            .Where(rolePermission => !existingRolePermissions.Any(existing =>
                existing.RoleId == rolePermission.RoleId && existing.PermissionName == rolePermission.PermissionName))
            .ToList();

        if (newRolePermissions.Count == 0)
            return;

        foreach (var rolePermission in newRolePermissions)
        {
            if (rolePermission.Id == Guid.Empty)
                rolePermission.Id = Guid.NewGuid();
        }

        context.RolePermissions.AddRange(newRolePermissions);
        context.SaveChanges();
    }
}

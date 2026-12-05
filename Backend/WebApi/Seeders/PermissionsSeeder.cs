using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.WebApi.Seeders;

public static class PermissionsSeeder
{
    public static void SeedPermissions(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var applicationDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        SeedPermissions(Permissions.PermissionSet(), applicationDbContext);
    }

    private static void SeedPermissions(Permission[] permissions, AppDbContext context)
    {
        context.Database.Migrate();

        var existingPermissionNames = new HashSet<string>(context.Permissions.Select(permission => permission.Name));
        var newPermissions = permissions.Where(permission => !existingPermissionNames.Contains(permission.Name)).ToList();

        if (newPermissions.Count > 0)
        {
            foreach (var permission in newPermissions)
                permission.ChildPermissions ??= [];

            context.Permissions.AddRange(newPermissions);
            context.SaveChanges();
        }

        var permissionsByName = permissions.ToDictionary(permission => permission.Name);
        var existingPermissions = context.Permissions.ToList();
        var hasChanges = false;

        foreach (var existingPermission in existingPermissions)
        {
            if (!permissionsByName.TryGetValue(existingPermission.Name, out var sourcePermission))
                continue;

            if (existingPermission.GroupName != sourcePermission.GroupName
                || existingPermission.Group != sourcePermission.Group
                || existingPermission.DisplayName != sourcePermission.DisplayName
                || existingPermission.ShortName != sourcePermission.ShortName
                || existingPermission.ParentPermissionName != sourcePermission.ParentPermissionName
                || existingPermission.PermissionType != sourcePermission.PermissionType
                || existingPermission.Portal != sourcePermission.Portal)
            {
                existingPermission.GroupName = sourcePermission.GroupName;
                existingPermission.Group = sourcePermission.Group;
                existingPermission.DisplayName = sourcePermission.DisplayName;
                existingPermission.ShortName = sourcePermission.ShortName;
                existingPermission.ParentPermissionName = sourcePermission.ParentPermissionName;
                existingPermission.PermissionType = sourcePermission.PermissionType;
                existingPermission.Portal = sourcePermission.Portal;
                hasChanges = true;
            }
        }

        if (hasChanges)
            context.SaveChanges();

        var permissionNamesToKeep = new HashSet<string>(permissions.Select(permission => permission.Name));
        var permissionsToDelete = context.Permissions.Where(permission => !permissionNamesToKeep.Contains(permission.Name)).ToList();

        if (permissionsToDelete.Count > 0)
        {
            context.Permissions.RemoveRange(permissionsToDelete);
            context.SaveChanges();
        }
    }
}

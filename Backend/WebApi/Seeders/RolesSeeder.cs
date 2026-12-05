using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.WebApi.Seeders;

public static class RolesSeeder
{
    public static void SeedRoles(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var applicationDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        SeedRoles(applicationDbContext);
    }

    private static void SeedRoles(AppDbContext context)
    {
        context.Database.Migrate();
        EnsureRole(context, Roles.SystemOwner);
        EnsureRole(context, Roles.ServiceOwner);
    }

    private static void EnsureRole(AppDbContext context, Role source)
    {
        var existing = context.Roles.IgnoreQueryFilters().FirstOrDefault(role => role.Id == source.Id);
        if (existing != null)
        {
            if (existing.Portal != source.Portal)
            {
                existing.Portal = source.Portal;
                context.SaveChanges();
            }
            return;
        }

        context.Roles.Add(new Role
        {
            Id = source.Id,
            TenantId = source.TenantId,
            ServiceId = source.ServiceId,
            Portal = source.Portal,
            Name = source.Name,
            Code = source.Code,
            Description = source.Description,
            DefaultLoginPage = source.DefaultLoginPage,
            HaveCustomPermissions = source.HaveCustomPermissions,
            IsSuper = source.IsSuper
        });
        context.SaveChanges();
    }
}

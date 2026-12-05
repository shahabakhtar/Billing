using Billing.Application.Config;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Billing.WebApi.Seeders;

public static class SystemUserSeeder
{
    public static readonly Guid SystemUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    /// <summary>
    /// Creates the first system admin from the SeedAdmin configuration section.
    /// Runs only while no system user exists, so a changed password in configuration never overwrites a real account.
    /// </summary>
    public static void SeedSystemUser(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var exists = context.Users.IgnoreQueryFilters().Any(user => user.Portal == Portal.System);
        if (exists)
            return;

        var seed = scope.ServiceProvider.GetRequiredService<IOptions<SeedAdminConfig>>().Value;
        var errors = seed.Validate();
        if (errors.Count > 0)
            throw new InvalidOperationException(
                "No system admin exists and the SeedAdmin configuration cannot create one: " + string.Join(" ", errors));

        context.Users.Add(new User
        {
            Id = SystemUserId,
            Portal = Portal.System,
            TenantId = null,
            ServiceId = null,
            RoleId = Roles.SystemOwnerId,
            Title = "Mr.",
            FirstName = "Admin",
            LastName = "User",
            Email = seed.Email.Trim(),
            UserName = seed.Email.Trim(),
            EmailConfirmed = true,
            PasswordHash = PasswordHasher.Hash(seed.Password),
            PhoneNumber = string.Empty,
            IsSuper = true,
            AuthStatus = AuthStatus.Active,
            Color = "#007bff",
            TimeZone = "UTC"
        });
        context.SaveChanges();
    }
}

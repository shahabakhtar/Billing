using Billing.WebApi.Seeders;

namespace Billing.WebApi.Extensions;

public static class DatabaseSeeder
{
    public static void Seed(this WebApplication app)
    {
        app.SeedApplications();
        app.SeedBillingGateways();
        app.SeedUnrestrictedPlan();
        app.SeedCountries();
        app.SeedPermissions();
        app.SeedRoles();
        app.SeedRolePermissions();
        app.SeedSystemUser();
    }
}

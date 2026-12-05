using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in memory against a throwaway PostgreSQL container.
/// Startup runs the same migrations and seeders as production, so every test sees a freshly seeded database.
/// </summary>
public sealed class BillingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("billing_tests")
        .Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // Added last, so these values win over every appsettings file (including appsettings.Development.json).
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = _database.GetConnectionString(),
            ["Jwt:Key"] = TestSettings.JwtKey,
            ["Jwt:Issuer"] = TestSettings.JwtIssuer,
            ["Jwt:Audience"] = TestSettings.JwtAudience,
            ["SeedAdmin:Email"] = TestSettings.AdminEmail,
            ["SeedAdmin:Password"] = TestSettings.AdminPassword
        }));
    }

    public async Task InitializeAsync() => await _database.StartAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

/// <summary>
/// All API tests share one container and one app instance; xUnit runs the tests in this collection one at a time.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<BillingApiFactory>
{
    public const string Name = "Api";
}

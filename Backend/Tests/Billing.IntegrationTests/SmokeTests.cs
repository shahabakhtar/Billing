using System.Net;
using System.Net.Http.Json;
using Billing.IntegrationTests.Infrastructure;
using Billing.Infrastructure.Persistence;
using Billing.WebApi.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SmokeTests
{
    private readonly BillingApiFactory _factory;

    public SmokeTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Database_IsMigrated_AndMatchesTheModel()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.False(context.Database.HasPendingModelChanges(), "The EF model has changes that no migration covers.");
    }

    [Fact]
    public async Task SeededSystemAdmin_CanLogIn()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/admin/login",
            new { email = TestSettings.AdminEmail, password = TestSettings.AdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var data = body.RootElement.GetProperty("data");
        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("token").GetString()));
        Assert.Equal("System", data.GetProperty("user").GetProperty("portal").GetString());
    }

    [Fact]
    public async Task Login_WithAWrongPassword_Returns401()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/admin/login",
            new { email = TestSettings.AdminEmail, password = "wrong-password-1" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutAToken_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithTheAdminToken_ReturnsTheSeededAdmin()
    {
        var client = await _factory.CreateSystemAdminClientAsync();

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        Assert.Equal(SystemUserSeeder.SystemUserId, body.RootElement.GetProperty("data").GetProperty("id").GetGuid());
    }
}

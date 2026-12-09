using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Helpers;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Invoices.InvoiceStructureTests;

namespace Billing.IntegrationTests.Regions;

[Collection(ApiCollection.Name)]
public class AdminRegionTests
{
    private const string Password = "Tests-Password-1";

    private readonly BillingApiFactory _factory;

    public AdminRegionTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Create_SavesTheRegion_WithAnUppercaseCode()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var code = $"gulf-{Marker()}";

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(code, "Gulf", "AED", sortOrder: 2));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal(code.ToUpperInvariant(), data.GetProperty("code").GetString());
        Assert.Equal("Gulf", data.GetProperty("name").GetString());
        Assert.Equal("AED", data.GetProperty("currency").GetString());
        Assert.Equal(2, data.GetProperty("sortOrder").GetInt32());
        Assert.False(data.GetProperty("hasPrices").GetBoolean());
        Assert.Empty(data.GetProperty("countries").EnumerateArray());
    }

    [Fact]
    public async Task TheFirstRegion_BecomesTheDefault_AndMustBeActive()
    {
        await ClearDefaultAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var inactive = await admin.PostAsJsonAsync("/api/admin/regions", Save($"R{Marker()}", "Global", "USD", isActive: false));
        using var active = await admin.PostAsJsonAsync("/api/admin/regions", Save($"R{Marker()}", "Global", "USD"));

        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
        Assert.Equal("IsActive", (await FirstErrorAsync(inactive)).GetProperty("key").GetString());
        Assert.True((await DataAsync(active)).GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task MarkingAnotherRegionDefault_MovesTheDefault()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var first = await CreateAsync(admin, isDefault: true);
        var second = await CreateAsync(admin);

        using var response = await admin.PutAsJsonAsync($"/api/admin/regions/{second}", Save($"R{Marker()}", "Second", "USD", isDefault: true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var defaults = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingRegions
            .Where(region => region.IsDefault).Select(region => region.Id).ToListAsync();
        Assert.Equal([second], defaults);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task TheDefaultRegion_CannotBeUnsetOrDeactivated()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin, isDefault: true);

        using var unset = await admin.PutAsJsonAsync($"/api/admin/regions/{id}", Save($"R{Marker()}", "Default", "USD"));
        using var deactivate = await admin.PutAsJsonAsync($"/api/admin/regions/{id}", Save($"R{Marker()}", "Default", "USD", isActive: false, isDefault: true));

        Assert.Equal(HttpStatusCode.BadRequest, unset.StatusCode);
        Assert.Equal("IsDefault", (await FirstErrorAsync(unset)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);
    }

    [Fact]
    public async Task ACodeInUse_IsRefused_IgnoringCase()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var code = $"dup-{Marker()}";
        await CreateAsync(admin, code: code);

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(code.ToUpperInvariant(), "Copy", "USD"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("Code", error.GetProperty("key").GetString());
        Assert.Equal($"There's already a region with code {code.ToUpperInvariant()}. Choose another code.", error.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("", "Gulf", "Code")]
    [InlineData("has space", "Gulf", "Code")]
    [InlineData("OK-1", "  ", "Name")]
    public async Task InvalidInput_IsRefused(string code, string name, string key)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(code, name, "USD"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(key, (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task TheCurrency_IsLockedOncePlansArePricedInTheRegion()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var subscription = await SeedSubscriptionAsync(_factory);
        var regionId = await RegionOfPriceAsync(subscription.BillingPlanPriceId);
        var unpriced = await CreateAsync(admin);

        using var priced = await admin.PutAsJsonAsync($"/api/admin/regions/{regionId}", Save($"R{Marker()}", "Test", "USD"));
        using var free = await admin.PutAsJsonAsync($"/api/admin/regions/{unpriced}", Save($"R{Marker()}", "Test", "AED"));

        Assert.Equal(HttpStatusCode.BadRequest, priced.StatusCode);
        Assert.Equal("Currency", (await FirstErrorAsync(priced)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
    }

    [Fact]
    public async Task Countries_AreAddedAndRemovedOneByOne()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin, name: "Nordics");

        await AddCountryAsync(admin, id, "is");
        await AddCountryAsync(admin, id, "LI");
        using var again = await AddCountryAsync(admin, id, "LI");
        using var removed = await RemoveCountryAsync(admin, id, "is");
        using var missing = await RemoveCountryAsync(admin, id, "IS");

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("Liechtenstein is already in Nordics.", (await FirstErrorAsync(again)).GetProperty("message").GetString());
        var countries = (await DataAsync(removed)).GetProperty("countries").EnumerateArray()
            .Select(country => country.GetProperty("code").GetString()).ToArray();
        Assert.Equal(["LI"], countries);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await RemoveCountryAsync(admin, id, "LI");
    }

    [Fact]
    public async Task ACountryInAnotherRegion_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var gulf = await CreateAsync(admin, name: "Gulf");
        var other = await CreateAsync(admin);
        await AddCountryAsync(admin, gulf, "SM");

        using var response = await AddCountryAsync(admin, other, "SM");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("San Marino is already in Gulf. Remove it there first.", (await FirstErrorAsync(response)).GetProperty("message").GetString());
        await RemoveCountryAsync(admin, gulf, "SM");
    }

    [Fact]
    public async Task ACountry_IsMovedInOneStep_FromAnotherRegionOrFromNone()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var from = await CreateAsync(admin, name: "Alps");
        var to = await CreateAsync(admin, name: "Europe");
        await AddCountryAsync(admin, from, "MC");

        using var moved = await MoveCountryAsync(admin, to, "mc");
        using var fresh = await MoveCountryAsync(admin, to, "VA");
        using var again = await MoveCountryAsync(admin, to, "MC");
        using var unknown = await MoveCountryAsync(admin, to, "ZZ");
        using var left = await admin.GetAsync($"/api/admin/regions/{from}");

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(["MC", "VA"], (await DataAsync(fresh)).GetProperty("countries").EnumerateArray()
            .Select(country => country.GetProperty("code").GetString()).Order().ToArray());
        Assert.Empty((await DataAsync(left)).GetProperty("countries").EnumerateArray());
        Assert.Equal("Monaco is already in Europe.", (await FirstErrorAsync(again)).GetProperty("message").GetString());
        Assert.Equal("CountryCode", (await FirstErrorAsync(unknown)).GetProperty("key").GetString());
        await RemoveCountryAsync(admin, to, "MC");
        await RemoveCountryAsync(admin, to, "VA");
    }

    [Fact]
    public async Task TheCountryRemovalCheck_CountsWhoWouldFallBackToTheDefault()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var subscription = await SeedSubscriptionAsync(_factory);
        var regionId = await RegionOfPriceAsync(subscription.BillingPlanPriceId);
        await SeedOrganizationInCountryAsync(subscription, "AD");
        await AddCountryAsync(admin, regionId, "AD");

        using var scope = _factory.Services.CreateScope();
        var impact = await scope.ServiceProvider.GetRequiredService<RegionService>().GetCountryRemovalImpact(regionId, "ad");

        Assert.Equal("Andorra", impact.CountryName);
        Assert.Equal("Test", impact.RegionName);
        Assert.False(impact.FallsBackToSameRegion);
        Assert.Equal(1, impact.Organizations);
        Assert.Equal(1, impact.CurrentSubscriptions);
        Assert.Equal(1, impact.RenewalsDueSoon);
        Assert.Equal(14, impact.RenewalsWindowDays);
        // The plan is priced only in its own region, so after falling back to the default it would not renew.
        Assert.Equal(1, impact.SubscriptionsWithoutFallbackPrice);
        await RemoveCountryAsync(admin, regionId, "AD");
    }

    [Fact]
    public async Task AnUnknownCountry_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin);

        using var response = await AddCountryAsync(admin, id, "ZZ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("CountryCode", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task CountryLookup_ShowsTheRegionEachCountryIsIn()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin, name: "Alps");
        await AddCountryAsync(admin, id, "AD");

        using var response = await admin.PostAsJsonAsync("/api/admin/countries/lookup", new { searchTerm = "andorra" });

        var andorra = Assert.Single((await DataAsync(response)).GetProperty("items").EnumerateArray());
        Assert.Equal("AD", andorra.GetProperty("code").GetString());
        Assert.Equal("Alps", andorra.GetProperty("regionName").GetString());
        await RemoveCountryAsync(admin, id, "AD");
    }

    [Fact]
    public async Task ACountry_IsPricedInItsActiveRegion_OtherwiseTheDefault()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var fallback = await CreateAsync(admin, isDefault: true);
        var vatican = await CreateAsync(admin, name: "Vatican");
        await AddCountryAsync(admin, vatican, "VA");

        var mapped = await ResolveAsync("va");
        var unmapped = await ResolveAsync("FO");
        await admin.PutAsJsonAsync($"/api/admin/regions/{vatican}", Save($"R{Marker()}", "Vatican", "USD", isActive: false));
        var inactive = await ResolveAsync("VA");

        Assert.Equal(vatican, mapped!.Id);
        Assert.Equal(fallback, unmapped!.Id);
        Assert.Equal(fallback, inactive!.Id);
        await RemoveCountryAsync(admin, vatican, "VA");
    }

    [Fact]
    public async Task List_NeedsReadRegions_ButLookupAlsoOpensToPlanEditors()
    {
        var planEditor = await ClientWithPermissionsAsync(Permissions.PlansUpdate);
        var reader = await ClientWithPermissionsAsync(Permissions.RegionsRead);

        using var lookup = await planEditor.PostAsJsonAsync("/api/admin/regions/lookup", new { });
        using var list = await planEditor.PostAsJsonAsync("/api/admin/regions/list", new { });
        using var readerList = await reader.PostAsJsonAsync("/api/admin/regions/list", new { });
        using var readerCreate = await reader.PostAsJsonAsync("/api/admin/regions", Save($"R{Marker()}", "Nope", "USD"));

        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readerList.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerCreate.StatusCode);
    }

    [Fact]
    public async Task AMissingRegion_IsNotFound()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.GetAsync($"/api/admin/regions/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TheDatabase_RefusesTwoDefaults_AnInactiveDefault_AndACountryInTwoRegions()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        await CreateAsync(admin, isDefault: true);
        var first = await CreateAsync(admin);
        var second = await CreateAsync(admin);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddRegionAsync(isDefault: true, isActive: true));
        await Assert.ThrowsAsync<DbUpdateException>(() => AddRegionAsync(isDefault: true, isActive: false));

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.BillingCountries.AddRange(
            new BillingCountry { Id = Guid.NewGuid(), BillingRegionId = first, CountryCode = "GL" },
            new BillingCountry { Id = Guid.NewGuid(), BillingRegionId = second, CountryCode = "GL" });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    private static object Save(string code, string name, string currency, bool isActive = true, bool isDefault = false, int sortOrder = 0)
        => new { code, name, currency, isActive, isDefault, sortOrder };

    private async Task<Guid> CreateAsync(HttpClient admin, string? code = null, string name = "Test", bool isDefault = false)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(code ?? $"R{Marker()}", name, "USD", isDefault: isDefault));
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> AddCountryAsync(HttpClient admin, Guid id, string countryCode)
        => admin.PostAsJsonAsync($"/api/admin/regions/{id}/countries", new { countryCode });

    private static Task<HttpResponseMessage> RemoveCountryAsync(HttpClient admin, Guid id, string countryCode)
        => admin.DeleteAsync($"/api/admin/regions/{id}/countries/{countryCode}");

    private static Task<HttpResponseMessage> MoveCountryAsync(HttpClient admin, Guid id, string countryCode)
        => admin.PutAsync($"/api/admin/regions/{id}/countries/{countryCode}", null);

    // An organization in the country whose subscription is current and renews in 3 days.
    private async Task SeedOrganizationInCountryAsync(TenantSubscription subscription, string countryCode)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Organizations.Add(new Organization
        {
            Id = subscription.TenantId, Name = "Acme", Slug = $"acme-{Marker()}", CreatedAt = DateTime.UtcNow,
            Detail = new OrganizationDetail { Id = Guid.NewGuid(), TenantId = subscription.TenantId, LegalName = "Acme", CountryCode = countryCode }
        });
        var saved = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(entity => entity.Id == subscription.Id);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        saved.IsCurrent = true;
        saved.CurrentPeriodStart = today.AddDays(-27);
        saved.CurrentPeriodEnd = today.AddDays(3);
        await context.SaveChangesAsync();
    }

    private async Task<Billing.Application.DTO.RegionOptionDto?> ResolveAsync(string countryCode)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RegionService>().ResolveForCountry(countryCode);
    }

    private async Task<Guid> RegionOfPriceAsync(Guid priceId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanPrices
            .Where(price => price.Id == priceId).Select(price => price.BillingRegionId).SingleAsync();
    }

    private async Task ClearDefaultAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingRegions
            .Where(region => region.IsDefault)
            .ExecuteUpdateAsync(setters => setters.SetProperty(region => region.IsDefault, false));
    }

    private async Task AddRegionAsync(bool isDefault, bool isActive)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.BillingRegions.Add(new BillingRegion
        {
            Id = Guid.NewGuid(), Code = $"R{Marker()}", Name = "Raw", Currency = Currency.USD, IsDefault = isDefault, IsActive = isActive
        });
        await context.SaveChangesAsync();
    }

    private async Task<HttpClient> ClientWithPermissionsAsync(params string[] permissions)
    {
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"Caller {Marker()}", Code = Marker() };
        role.RolePermissions = permissions
            .Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = permission })
            .ToList();
        var email = $"region.{Guid.NewGuid():N}@tests.local";
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.Roles.Add(role);
            context.Users.Add(new User
            {
                Id = Guid.NewGuid(), Portal = Portal.System, Email = email, UserName = email, FirstName = "Region", LastName = "Tester",
                PasswordHash = PasswordHasher.Hash(Password), AuthStatus = AuthStatus.Active, RoleId = role.Id
            });
            await context.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await client.LoginAsync(email, Password));
        return client;
    }

    private static string Marker() => Guid.NewGuid().ToString("N")[..10];

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}

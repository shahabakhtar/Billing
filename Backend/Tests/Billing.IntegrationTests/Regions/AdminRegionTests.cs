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
    public async Task Create_SavesTheRegion_WithACodeMadeFromTheName()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save($"  Gulf {marker} ", "AED"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal($"GULF-{marker.ToUpperInvariant()}", data.GetProperty("code").GetString());
        Assert.Equal($"Gulf {marker}", data.GetProperty("name").GetString());
        Assert.Equal("AED", data.GetProperty("currency").GetString());
        Assert.False(data.GetProperty("hasPrices").GetBoolean());
        Assert.Empty(data.GetProperty("countries").EnumerateArray());
    }

    [Theory]
    [InlineData("EUR")]
    [InlineData("JPY")]
    [InlineData("KWD")]
    public async Task ARegion_CanUseAnyIsoCurrency(string currency)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save($"Money {Marker()}", currency));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(currency, (await DataAsync(response)).GetProperty("currency").GetString());
    }

    [Theory]
    [InlineData("NA")]
    [InlineData("XAU")]
    [InlineData("HRK")]
    public async Task ASpecialOrReplacedCurrency_IsRefused(string currency)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save($"Money {Marker()}", currency));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TheFirstRegion_BecomesTheDefault_AndMustBeActive()
    {
        await ClearDefaultAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();

        var name = $"Global {Marker()}";
        using var inactive = await admin.PostAsJsonAsync("/api/admin/regions", Save(name, "USD", isActive: false));
        using var active = await admin.PostAsJsonAsync("/api/admin/regions", Save(name, "USD"));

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

        using var response = await admin.PutAsJsonAsync($"/api/admin/regions/{second}", Save($"Second {Marker()}", "USD", isDefault: true));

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

        var name = $"Default {Marker()}";
        using var unset = await admin.PutAsJsonAsync($"/api/admin/regions/{id}", Save(name, "USD"));
        using var deactivate = await admin.PutAsJsonAsync($"/api/admin/regions/{id}", Save(name, "USD", isActive: false, isDefault: true));

        Assert.Equal(HttpStatusCode.BadRequest, unset.StatusCode);
        Assert.Equal("IsDefault", (await FirstErrorAsync(unset)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);
    }

    [Fact]
    public async Task ATakenCode_GetsTheNextFreeSuffix_AndARenameKeepsTheCode()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Dup {Marker()}";
        var code = name.ToUpperInvariant().Replace(' ', '-');

        using var first = await admin.PostAsJsonAsync("/api/admin/regions", Save(name, "USD"));
        using var second = await admin.PostAsJsonAsync("/api/admin/regions", Save($"{name}?", "USD"));
        using var third = await admin.PostAsJsonAsync("/api/admin/regions", Save($"{name}!", "USD"));
        var id = (await DataAsync(first)).GetProperty("id").GetGuid();
        var newName = $"Renamed {Marker()}";
        using var renamed = await admin.PutAsJsonAsync($"/api/admin/regions/{id}", Save(newName, "USD"));

        Assert.Equal(code, (await DataAsync(first)).GetProperty("code").GetString());
        Assert.Equal($"{code}-2", (await DataAsync(second)).GetProperty("code").GetString());
        Assert.Equal($"{code}-3", (await DataAsync(third)).GetProperty("code").GetString());
        var after = await DataAsync(renamed);
        Assert.Equal(newName, after.GetProperty("name").GetString());
        Assert.Equal(code, after.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("")]
    public async Task ABlankName_IsRefused(string name)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        const string key = "Name";

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(name, "USD"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(key, (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task TheCurrency_IsLockedOncePlansArePricedInTheRegion_AndOtherwiseTheNameAndCurrencyCanChange()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var subscription = await SeedSubscriptionAsync(_factory);
        var regionId = await RegionOfPriceAsync(subscription.BillingPlanPriceId);
        var unpriced = await CreateAsync(admin);
        using var before = await admin.GetAsync($"/api/admin/regions/{unpriced}");
        var code = (await DataAsync(before)).GetProperty("code").GetString();
        var renamed = $"Free {Marker()}";

        using var priced = await admin.PutAsJsonAsync($"/api/admin/regions/{regionId}", Save($"Priced {Marker()}", "USD"));
        using var free = await admin.PutAsJsonAsync($"/api/admin/regions/{unpriced}", Save(renamed, "EUR"));

        Assert.Equal(HttpStatusCode.BadRequest, priced.StatusCode);
        Assert.Equal("Currency", (await FirstErrorAsync(priced)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
        var saved = await DataAsync(free);
        Assert.Equal(renamed, saved.GetProperty("name").GetString());
        Assert.Equal("EUR", saved.GetProperty("currency").GetString());
        Assert.Equal(code, saved.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Countries_AreAddedAndRemovedOneByOne()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Nordics {Marker()}";
        var id = await CreateAsync(admin, name);

        await AddCountryAsync(admin, id, "is");
        await AddCountryAsync(admin, id, "LI");
        using var again = await AddCountryAsync(admin, id, "LI");
        using var removed = await RemoveCountryAsync(admin, id, "is");
        using var missing = await RemoveCountryAsync(admin, id, "IS");

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal($"Liechtenstein is already in {name}.", (await FirstErrorAsync(again)).GetProperty("message").GetString());
        var countries = (await DataAsync(removed)).GetProperty("countries").EnumerateArray()
            .Select(country => country.GetProperty("code").GetString()!).ToArray();
        Assert.Equal(["LI"], countries);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await RemoveCountryAsync(admin, id, "LI");
    }

    [Fact]
    public async Task ACountryInAnotherRegion_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Gulf {Marker()}";
        var gulf = await CreateAsync(admin, name);
        var other = await CreateAsync(admin);
        await AddCountryAsync(admin, gulf, "SM");

        using var response = await AddCountryAsync(admin, other, "SM");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal($"San Marino is already in {name}. Remove it there first.", (await FirstErrorAsync(response)).GetProperty("message").GetString());
        await RemoveCountryAsync(admin, gulf, "SM");
    }

    [Fact]
    public async Task ACountry_IsMovedInOneStep_FromAnotherRegionOrFromNone()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var from = await CreateAsync(admin);
        var toName = $"Europe {Marker()}";
        var to = await CreateAsync(admin, toName);
        await AddCountryAsync(admin, from, "MC");

        using var moved = await MoveCountryAsync(admin, to, "mc");
        using var fresh = await MoveCountryAsync(admin, to, "VA");
        using var again = await MoveCountryAsync(admin, to, "MC");
        using var unknown = await MoveCountryAsync(admin, to, "ZZ");
        using var left = await admin.GetAsync($"/api/admin/regions/{from}");

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(["MC", "VA"], (await DataAsync(fresh)).GetProperty("countries").EnumerateArray()
            .Select(country => country.GetProperty("code").GetString()!).Order().ToArray());
        Assert.Empty((await DataAsync(left)).GetProperty("countries").EnumerateArray());
        Assert.Equal($"Monaco is already in {toName}.", (await FirstErrorAsync(again)).GetProperty("message").GetString());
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
        Assert.StartsWith("Test ", impact.RegionName);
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
        var name = $"Alps {Marker()}";
        var id = await CreateAsync(admin, name);
        await AddCountryAsync(admin, id, "AD");

        using var response = await admin.PostAsJsonAsync("/api/admin/countries/lookup", new { searchTerm = "andorra" });

        var andorra = Assert.Single((await DataAsync(response)).GetProperty("items").EnumerateArray());
        Assert.Equal("AD", andorra.GetProperty("code").GetString());
        Assert.Equal(name, andorra.GetProperty("regionName").GetString());
        await RemoveCountryAsync(admin, id, "AD");
    }

    [Fact]
    public async Task ACountry_IsPricedInItsActiveRegion_OtherwiseTheDefault()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var fallback = await CreateAsync(admin, isDefault: true);
        var vaticanName = $"Vatican {Marker()}";
        var vatican = await CreateAsync(admin, vaticanName);
        await AddCountryAsync(admin, vatican, "VA");

        var mapped = await ResolveAsync("va");
        var unmapped = await ResolveAsync("FO");
        await admin.PutAsJsonAsync($"/api/admin/regions/{vatican}", Save(vaticanName, "USD", isActive: false));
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
        using var readerCreate = await reader.PostAsJsonAsync("/api/admin/regions", Save($"Nope {Marker()}", "USD"));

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

    [Fact]
    public async Task TheList_ShowsEachRegionsCountries_AndItsGatewaysInCheckoutOrder()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Rows {Marker()}";
        var id = await CreateAsync(admin, name);
        await AddCountryAsync(admin, id, "LU");
        await AddCountryAsync(admin, id, "BE");

        using var response = await admin.PostAsJsonAsync("/api/admin/regions/list", new { searchTerm = name });

        var row = Assert.Single((await DataAsync(response)).GetProperty("items").EnumerateArray());
        Assert.Equal(["Belgium", "Luxembourg"], row.GetProperty("countries").EnumerateArray()
            .Select(country => country.GetProperty("name").GetString()!).ToArray());
        var cash = Assert.Single(row.GetProperty("gateways").EnumerateArray());
        Assert.True(cash.GetProperty("isCash").GetBoolean());
        Assert.True(cash.GetProperty("isEnabled").GetBoolean());
        Assert.False(row.GetProperty("hasOnlineGateway").GetBoolean());
        await RemoveCountryAsync(admin, id, "LU");
        await RemoveCountryAsync(admin, id, "BE");
    }

    [Theory]
    [InlineData("monten")]
    [InlineData("me")]
    public async Task SearchingACountry_FindsTheRegionItIsIn(string term)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin);
        await AddCountryAsync(admin, id, "ME");

        using var response = await admin.PostAsJsonAsync("/api/admin/regions/list", new { searchTerm = term, pageSize = 100 });

        Assert.Contains((await DataAsync(response)).GetProperty("items").EnumerateArray(), row => row.GetProperty("id").GetGuid() == id);
        await RemoveCountryAsync(admin, id, "ME");
    }

    [Fact]
    public async Task TheList_SortsByName_CurrencyCode_AndActiveFirst()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();
        // AFN is 971 and USD is 840, so the ISO number orders them the other way from the code.
        var usd = await CreateAsync(admin, $"Zulu {marker}", currency: "USD");
        var afn = await CreateAsync(admin, $"Alpha {marker}", currency: "AFN");
        (await admin.PutAsJsonAsync($"/api/admin/regions/{afn}", Save($"Alpha {marker}", "AFN", isActive: false))).EnsureSuccessStatusCode();

        Assert.Equal([usd, afn], await IdsAsync(admin, marker, sortBy: "createdAt"));
        Assert.Equal([afn, usd], await IdsAsync(admin, marker, sortBy: "name"));
        Assert.Equal([usd, afn], await IdsAsync(admin, marker, sortBy: "name", sortMode: "desc"));
        Assert.Equal([afn, usd], await IdsAsync(admin, marker, sortBy: "currency"));
        Assert.Equal([usd, afn], await IdsAsync(admin, marker, sortBy: "status"));
        Assert.Equal([afn, usd], await IdsAsync(admin, marker, sortBy: "status", sortMode: "desc"));
        Assert.Equal([usd, afn], await IdsAsync(admin, marker, sortBy: "countries"));
    }

    [Fact]
    public async Task TheList_IsInTheOrderRegionsWereCreated()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();
        var older = await CreateAsync(admin, $"Zulu {marker}");
        var newer = await CreateAsync(admin, $"Alpha {marker}");

        using var response = await admin.PostAsJsonAsync("/api/admin/regions/list", new { searchTerm = marker });

        Assert.Equal([older, newer], (await DataAsync(response)).GetProperty("items").EnumerateArray()
            .Select(row => row.GetProperty("id").GetGuid()).ToArray());
    }

    [Fact]
    public async Task ADuplicateName_IsRefused_OnCreateAndOnRename_IgnoringCase()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Taken {Marker()}";
        await CreateAsync(admin, name);
        var other = await CreateAsync(admin);

        using var create = await admin.PostAsJsonAsync("/api/admin/regions", Save($" {name.ToUpperInvariant()} ", "USD"));
        using var rename = await admin.PutAsJsonAsync($"/api/admin/regions/{other}", Save(name.ToLowerInvariant(), "USD"));

        foreach (var response in new[] { create, rename })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await FirstErrorAsync(response);
            Assert.Equal("Name", error.GetProperty("key").GetString());
            Assert.StartsWith("A region called ", error.GetProperty("message").GetString());
        }
    }

    [Fact]
    public async Task TheNameCheck_SaysWhetherAnotherRegionHasTheName()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Check {Marker()}";
        var id = await CreateAsync(admin, name);

        async Task<bool> TakenAsync(string query)
        {
            using var response = await admin.GetAsync($"/api/admin/regions/name-taken?{query}");
            response.EnsureSuccessStatusCode();
            return (await DataAsync(response)).GetProperty("taken").GetBoolean();
        }

        Assert.True(await TakenAsync($"name={Uri.EscapeDataString(name.ToUpperInvariant())}"));
        Assert.False(await TakenAsync($"name={Uri.EscapeDataString(name)}&exceptId={id}"));
        Assert.False(await TakenAsync($"name={Uri.EscapeDataString(name + " new")}"));
        Assert.False(await TakenAsync("name="));
    }

    [Fact]
    public async Task SetDefault_MovesTheDefault_AndRefusesAnInactiveRegion()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var current = await CreateAsync(admin, isDefault: true);
        var next = await CreateAsync(admin);
        var inactiveName = $"Off {Marker()}";
        var inactive = await CreateAsync(admin, inactiveName);
        (await admin.PutAsJsonAsync($"/api/admin/regions/{inactive}", Save(inactiveName, "USD", isActive: false))).Dispose();

        using var moved = await admin.PutAsync($"/api/admin/regions/{next}/default", null);
        using var again = await admin.PutAsync($"/api/admin/regions/{next}/default", null);
        using var refused = await admin.PutAsync($"/api/admin/regions/{inactive}/default", null);

        Assert.True((await DataAsync(moved)).GetProperty("isDefault").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("Switch the region on before making it the default.", (await FirstErrorAsync(refused)).GetProperty("message").GetString());
        using var scope = _factory.Services.CreateScope();
        var defaults = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingRegions
            .Where(region => region.IsDefault).Select(region => region.Id).ToListAsync();
        Assert.Equal([next], defaults);
        Assert.NotEqual(current, next);
    }

    private static object Save(string name, string currency, bool isActive = true, bool isDefault = false)
        => new { name, currency, isActive, isDefault };

    private async Task<Guid[]> IdsAsync(HttpClient admin, string searchTerm, string? sortBy = null, string sortMode = "asc")
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/regions/list", new { searchTerm, sortBy, sortMode, pageSize = 100 });
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).ToArray();
    }

    private async Task<Guid> CreateAsync(HttpClient admin, string? name = null, bool isDefault = false, string currency = "USD")
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(name ?? $"Test {Marker()}", currency, isDefault: isDefault));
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
        return await scope.ServiceProvider.GetRequiredService<RegionService>().GetRegionForCountry(countryCode);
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
            Id = Guid.NewGuid(), Code = $"R{Marker()}", Name = $"Raw {Marker()}", Currency = Currency.USD, IsDefault = isDefault, IsActive = isActive
        });
        await context.SaveChangesAsync();
    }

    private Task<HttpClient> ClientWithPermissionsAsync(params string[] permissions) => ClientWithPermissionsAsync(_factory, permissions);

    internal static async Task<HttpClient> ClientWithPermissionsAsync(BillingApiFactory factory, params string[] permissions)
    {
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"Caller {Marker()}", Code = Marker() };
        role.RolePermissions = permissions
            .Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = permission })
            .ToList();
        var email = $"region.{Guid.NewGuid():N}@tests.local";
        using (var scope = factory.Services.CreateScope())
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

        var client = factory.CreateClient();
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

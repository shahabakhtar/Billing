using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.WebApi.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class UnrestrictedPlanTests
{
    private const string RefusedMessage = "Unrestricted is our internal plan. It can't be edited, repriced, published, switched off or deleted.";

    private readonly BillingApiFactory _factory;

    public UnrestrictedPlanTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Seeded_WithEveryFeatureOn_QuotasUnlimited_AndAFreeCashPriceInEveryRegion()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Regions added straight to the database by other tests get their price on the next seed, as at startup.
        UnrestrictedPlanSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var plan = await LoadPlanAsync(context);
        Assert.Equal(UnrestrictedPlan.Code, plan.Code);
        Assert.Equal(UnrestrictedPlan.Name, plan.Name);
        Assert.Equal(BillingInterval.Yearly, plan.Interval);
        Assert.False(plan.IsPublic);
        Assert.True(plan.IsActive);

        var version = plan.Versions.Single();
        Assert.Equal(BillingPlanVersionStatus.Published, version.Status);
        Assert.Equal(0, version.TrialDays);

        var applicationIds = await context.Applications.Select(application => application.Id).ToListAsync();
        Assert.Equal(applicationIds.Order(), version.Applications.Select(application => application.ApplicationId).Order());

        var catalog = await context.ApplicationFeatures.AsNoTracking().ToListAsync();
        var planFeatures = version.Applications.SelectMany(application => application.Features).ToDictionary(feature => feature.ApplicationFeatureId);
        Assert.Equal(catalog.Count, planFeatures.Count);
        foreach (var feature in catalog)
        {
            var planFeature = planFeatures[feature.Id];
            Assert.True(planFeature.IsEnabled);
            Assert.Equal(feature.Kind == FeatureKind.Quota, planFeature.IsUnlimited);
            Assert.Null(planFeature.Quantity);
            Assert.Equal(0, planFeature.MaxAdditionalQuantity);
        }

        var cashId = await CashIdAsync(context);
        var regions = await context.BillingRegions.AsNoTracking().ToListAsync();
        Assert.All(version.Prices, price => Assert.Equal(cashId, price.BillingGatewayId));
        foreach (var region in regions)
        {
            var price = Assert.Single(version.Prices, price => price.BillingRegionId == region.Id && price.IsActive);
            Assert.Equal(0, price.Amount);
            Assert.Equal(region.Currency, price.Currency);
        }
    }

    [Fact]
    public async Task Seeding_AddsWhatIsMissing_AndRunningItAgainChangesNothing()
    {
        await AddRegionAsync(await _factory.CreateSystemAdminClientAsync());
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        UnrestrictedPlanSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var plan = await LoadPlanAsync(context);
        var version = plan.Versions.Single();
        var removed = version.Applications.SelectMany(application => application.Features).First();
        var featureCount = version.Applications.Sum(application => application.Features.Count);
        var priceCount = version.Prices.Count;
        // A price a subscription uses can't be deleted; take one nobody is on.
        var usedPriceIds = await context.TenantSubscriptions.IgnoreQueryFilters().Select(subscription => subscription.BillingPlanPriceId).ToListAsync();
        var removedPrice = version.Prices.First(price => !usedPriceIds.Contains(price.Id));
        await context.BillingPlanFeatures.Where(feature => feature.Id == removed.Id).ExecuteDeleteAsync();
        await context.BillingPlanPrices.Where(price => price.Id == removedPrice.Id).ExecuteDeleteAsync();

        UnrestrictedPlanSeeder.Seed(context);
        context.ChangeTracker.Clear();
        UnrestrictedPlanSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var reseeded = (await LoadPlanAsync(context)).Versions.Single();
        Assert.Equal(featureCount, reseeded.Applications.Sum(application => application.Features.Count));
        Assert.Equal(priceCount, reseeded.Prices.Count);
        Assert.Contains(reseeded.Applications.SelectMany(application => application.Features), feature => feature.ApplicationFeatureId == removed.ApplicationFeatureId);
        Assert.Equal(1, await context.BillingPlans.CountAsync(entity => entity.IsUnrestricted));
    }

    [Fact]
    public async Task ANewRegion_GetsAFreeCashPrice_AndItsCurrencyCanStillChange()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Internal {Guid.NewGuid():N}"[..25];

        using var created = await admin.PostAsJsonAsync("/api/admin/regions", new { name, currency = "USD", isActive = true, isDefault = false });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var region = await DataAsync(created);
        var regionId = region.GetProperty("id").GetGuid();
        Assert.False(region.GetProperty("hasPrices").GetBoolean());
        Assert.All(region.GetProperty("gateways").EnumerateArray(), gateway => Assert.Equal(0, gateway.GetProperty("priceCount").GetInt32()));
        Assert.Equal(Currency.USD, (await PriceInAsync(regionId)).Currency);

        var isDefault = region.GetProperty("isDefault").GetBoolean();
        using var changed = await admin.PutAsJsonAsync($"/api/admin/regions/{regionId}", new { name, currency = "EUR", isActive = true, isDefault });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var price = await PriceInAsync(regionId);
        Assert.Equal(Currency.EUR, price.Currency);
        Assert.Equal(0, price.Amount);
    }

    [Fact]
    public async Task TheListAndThePage_ShowItAsUnrestricted()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PlanIdAsync();

        using var list = await admin.PostAsJsonAsync("/api/admin/plans/list", new { searchTerm = UnrestrictedPlan.Code, pageSize = 100 });
        var row = (await DataAsync(list)).GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == planId);
        Assert.True(row.GetProperty("isUnrestricted").GetBoolean());

        using var details = await admin.GetAsync($"/api/admin/plans/{planId}");
        var plan = await DataAsync(details);
        Assert.True(plan.GetProperty("isUnrestricted").GetBoolean());
        Assert.Equal("Yearly", plan.GetProperty("interval").GetString());
        Assert.Equal("Published", plan.GetProperty("currentVersion").GetProperty("status").GetString());
    }

    [Fact]
    public async Task AnotherPlan_CannotTakeItsName()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/plans", new { name = "unrestricted", interval = "Monthly" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Name", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task EveryChange_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        await AddRegionAsync(admin);
        var planId = await PlanIdAsync();
        Guid priceId, regionId, gatewayId;
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var price = (await LoadPlanAsync(context)).Versions.Single().Prices.First(price => price.IsActive);
            (priceId, regionId, gatewayId) = (price.Id, price.BillingRegionId, price.BillingGatewayId);
        }

        var plan = $"/api/admin/plans/{planId}";
        var calls = new List<Func<Task<HttpResponseMessage>>>
        {
            () => admin.PutAsJsonAsync(plan, new { name = "Unrestricted", description = "Changed", interval = "Yearly", isPublic = true }),
            () => admin.DeleteAsync(plan),
            () => admin.PutAsJsonAsync($"{plan}/applications", new { applications = Array.Empty<object>() }),
            () => admin.PutAsJsonAsync($"{plan}/prices", new { prices = Array.Empty<object>() }),
            () => admin.PostAsJsonAsync($"{plan}/prices", new { regionId, gatewayId, amount = 5, extras = Array.Empty<object>() }),
            () => admin.PutAsJsonAsync($"{plan}/prices/{priceId}", new { amount = 5, extras = Array.Empty<object>() }),
            () => admin.PostAsync($"{plan}/prices/{priceId}/switch-off", null),
            () => admin.PostAsync($"{plan}/prices/{priceId}/switch-on", null),
            () => admin.PostAsJsonAsync($"{plan}/publish", new { }),
            () => admin.PutAsJsonAsync($"{plan}/publish-schedule", new { publishAt = DateTime.UtcNow.AddDays(1) }),
            () => admin.DeleteAsync($"{plan}/publish-schedule"),
            () => admin.GetAsync($"{plan}/switch-off-impact"),
            () => admin.PostAsJsonAsync($"{plan}/switch-off", new { reason = "Testing" }),
            () => admin.PostAsJsonAsync($"{plan}/switch-on", new { })
        };

        foreach (var call in calls)
        {
            using var response = await call();
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(RefusedMessage, (await FirstErrorAsync(response)).GetProperty("message").GetString());
        }

        using var check = _factory.Services.CreateScope();
        var unchanged = await LoadPlanAsync(check.ServiceProvider.GetRequiredService<AppDbContext>());
        Assert.Equal(UnrestrictedPlan.Description, unchanged.Description);
        Assert.True(unchanged.IsActive);
        Assert.Contains(unchanged.Versions.Single().Prices, price => price.Id == priceId && price.IsActive && price.Amount == 0);
    }

    private static Task<BillingPlan> LoadPlanAsync(AppDbContext context)
        => context.BillingPlans
            .AsNoTracking()
            .Include(plan => plan.Versions).ThenInclude(version => version.Applications).ThenInclude(application => application.Features)
            .Include(plan => plan.Versions).ThenInclude(version => version.Prices)
            .SingleAsync(plan => plan.IsUnrestricted);

    private static async Task AddRegionAsync(HttpClient admin)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/regions",
            new { name = $"Internal {Guid.NewGuid():N}"[..25], currency = "USD", isActive = true, isDefault = false });
        response.EnsureSuccessStatusCode();
    }

    private async Task<Guid> PlanIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlans
            .Where(plan => plan.IsUnrestricted).Select(plan => plan.Id).SingleAsync();
    }

    private async Task<BillingPlanPrice> PriceInAsync(Guid regionId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cashId = await CashIdAsync(context);
        return await context.BillingPlanPrices.AsNoTracking()
            .SingleAsync(price => price.Version.Plan.IsUnrestricted && price.BillingRegionId == regionId && price.BillingGatewayId == cashId && price.IsActive);
    }

    private static Task<Guid> CashIdAsync(AppDbContext context)
        => context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Cash).Select(gateway => gateway.Id).SingleAsync();

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors").EnumerateArray().First().Clone();
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class PlanPricesTests
{
    private readonly BillingApiFactory _factory;

    public PlanPricesTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ADraft_SavesItsPrices_AndReadsThemBack()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);

        using var response = await SavePricesAsync(admin, setup.PlanId, Price(setup.RegionId, setup.CashId, 5000m, 300m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        var price = Assert.Single(data.GetProperty("prices").EnumerateArray());
        Assert.Equal(5000m, price.GetProperty("amount").GetDecimal());
        Assert.Equal("PKR", price.GetProperty("currency").GetString());
        Assert.True(price.GetProperty("isActive").GetBoolean());
        var extra = Assert.Single(price.GetProperty("extras").EnumerateArray());
        Assert.Equal(ApplicationFeatures.TimeLinksUsersId, extra.GetProperty("applicationFeatureId").GetGuid());
        Assert.Equal(300m, extra.GetProperty("amount").GetDecimal());
        Assert.Equal(ApplicationFeatures.TimeLinksUsersId,
            Assert.Single(data.GetProperty("extraFeatures").EnumerateArray()).GetProperty("applicationFeatureId").GetGuid());
        var region = data.GetProperty("regions").EnumerateArray().Single(entry => entry.GetProperty("id").GetGuid() == setup.RegionId);
        Assert.Equal(2, region.GetProperty("gateways").GetArrayLength());
    }

    [Fact]
    public async Task SavingADraftAgain_KeepsTheSameRow_AndRemovesPricesLeftOut()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);
        using var first = await SavePricesAsync(admin, setup.PlanId,
            Price(setup.RegionId, setup.CashId, 5000m, 300m), Price(setup.RegionId, setup.StripeId, 5500m, 350m));
        var cashId = PriceIdFor(await DataAsync(first), setup.CashId);

        using var second = await SavePricesAsync(admin, setup.PlanId, Price(setup.RegionId, setup.CashId, 4500m, 0m));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var price = Assert.Single((await DataAsync(second)).GetProperty("prices").EnumerateArray());
        Assert.Equal(cashId, price.GetProperty("id").GetGuid());
        Assert.Equal(4500m, price.GetProperty("amount").GetDecimal());
        Assert.Equal(0m, price.GetProperty("extras")[0].GetProperty("amount").GetDecimal());
    }

    public static TheoryData<string> BadDrafts => new()
    {
        "gateway not attached", "gateway switched off", "inactive region", "missing extra", "extra for a feature without extras",
        "negative amount", "rupees with paisa", "same region and gateway twice"
    };

    [Theory]
    [MemberData(nameof(BadDrafts))]
    public async Task ADraftPrice_IsRefused_WhenItBreaksARule(string rule)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);
        var polarId = await GatewayIdAsync(BillingGateways.Polar);
        if (rule == "gateway switched off")
            (await admin.PutAsJsonAsync($"/api/admin/regions/{setup.RegionId}/gateways/{setup.StripeId}", new { isEnabled = false })).EnsureSuccessStatusCode();
        if (rule == "inactive region")
            await SetRegionActiveAsync(setup.RegionId, false);

        object[] prices = rule switch
        {
            "gateway not attached" => [Price(setup.RegionId, polarId, 5000m, 300m)],
            "gateway switched off" => [Price(setup.RegionId, setup.StripeId, 5000m, 300m)],
            "missing extra" => [new { regionId = setup.RegionId, gatewayId = setup.CashId, amount = 5000m, extras = Array.Empty<object>() }],
            "extra for a feature without extras" => [new
            {
                regionId = setup.RegionId, gatewayId = setup.CashId, amount = 5000m,
                extras = new[] { Extra(ApplicationFeatures.TimeLinksUsersId, 300m), Extra(ApplicationFeatures.TimeLinksBlurScreenshotsId, 10m) }
            }],
            "negative amount" => [Price(setup.RegionId, setup.CashId, -1m, 300m)],
            "rupees with paisa" => [Price(setup.RegionId, setup.CashId, 5000.50m, 300m)],
            "same region and gateway twice" => [Price(setup.RegionId, setup.CashId, 5000m, 300m), Price(setup.RegionId, setup.CashId, 4000m, 300m)],
            _ => [Price(setup.RegionId, setup.CashId, 5000m, 300m)]
        };

        using var response = await SavePricesAsync(admin, setup.PlanId, prices);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Prices", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task APublishedPlan_RefusesTheWholeStep_ButAddsAPriceForANewGateway()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);
        (await SavePricesAsync(admin, setup.PlanId, Price(setup.RegionId, setup.CashId, 5000m, 300m))).Dispose();
        await PublishAsync(setup.PlanId);

        using var replace = await SavePricesAsync(admin, setup.PlanId, Price(setup.RegionId, setup.CashId, 1m, 1m));
        using var added = await admin.PostAsJsonAsync($"/api/admin/plans/{setup.PlanId}/prices", Price(setup.RegionId, setup.StripeId, 5500m, 350m));
        using var twice = await admin.PostAsJsonAsync($"/api/admin/plans/{setup.PlanId}/prices", Price(setup.RegionId, setup.CashId, 4000m, 300m));

        Assert.Equal(HttpStatusCode.BadRequest, replace.StatusCode);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.Equal(2, (await DataAsync(added)).GetProperty("prices").GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
    }

    [Fact]
    public async Task ChangingAPublishedPrice_KeepsTheOldRow_AndLinksTheNewOne()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);
        using var saved = await SavePricesAsync(admin, setup.PlanId, Price(setup.RegionId, setup.CashId, 5000m, 300m));
        var oldId = PriceIdFor(await DataAsync(saved), setup.CashId);
        await PublishAsync(setup.PlanId);

        using var changed = await admin.PutAsJsonAsync($"/api/admin/plans/{setup.PlanId}/prices/{oldId}",
            new { amount = 6000m, extras = new[] { Extra(ApplicationFeatures.TimeLinksUsersId, 400m) } });

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var prices = (await DataAsync(changed)).GetProperty("prices").EnumerateArray().ToList();
        Assert.Equal(2, prices.Count);
        var old = prices.Single(price => price.GetProperty("id").GetGuid() == oldId);
        var replacement = prices.Single(price => price.GetProperty("id").GetGuid() != oldId);
        Assert.False(old.GetProperty("isActive").GetBoolean());
        Assert.True(old.GetProperty("isReplaced").GetBoolean());
        Assert.Equal(5000m, old.GetProperty("amount").GetDecimal());
        Assert.True(replacement.GetProperty("isActive").GetBoolean());
        Assert.Equal(oldId, replacement.GetProperty("replacedPriceId").GetGuid());
        Assert.Equal(6000m, replacement.GetProperty("amount").GetDecimal());
        Assert.Equal(400m, replacement.GetProperty("extras")[0].GetProperty("amount").GetDecimal());

        using var switchOnOld = await admin.PostAsync($"/api/admin/plans/{setup.PlanId}/prices/{oldId}/switch-on", null);
        Assert.Equal(HttpStatusCode.BadRequest, switchOnOld.StatusCode);
    }

    [Fact]
    public async Task APublishedPrice_SwitchesOffAndOn_WithAWarningForTheDefaultRegionsLastPrice()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);
        var defaultRegionId = await DefaultRegionIdAsync();
        using var saved = await SavePricesAsync(admin, setup.PlanId, Price(defaultRegionId, setup.CashId, 5000m, 300m));
        var priceId = PriceIdFor(await DataAsync(saved), setup.CashId);
        await PublishAsync(setup.PlanId);

        using var impact = await admin.GetAsync($"/api/admin/plans/{setup.PlanId}/prices/{priceId}/switch-off-impact");
        Assert.Equal(HttpStatusCode.OK, impact.StatusCode);
        var warning = await DataAsync(impact);
        Assert.True(warning.GetProperty("isLastActivePriceInDefaultRegion").GetBoolean());
        Assert.Equal(0, warning.GetProperty("currentSubscriptionsInRegion").GetInt32());

        using var off = await admin.PostAsync($"/api/admin/plans/{setup.PlanId}/prices/{priceId}/switch-off", null);
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False(Assert.Single((await DataAsync(off)).GetProperty("prices").EnumerateArray()).GetProperty("isActive").GetBoolean());

        using var on = await admin.PostAsync($"/api/admin/plans/{setup.PlanId}/prices/{priceId}/switch-on", null);
        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        Assert.True(Assert.Single((await DataAsync(on)).GetProperty("prices").EnumerateArray()).GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task ADraft_RefusesOneAtATimeChanges()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);

        using var added = await admin.PostAsJsonAsync($"/api/admin/plans/{setup.PlanId}/prices", Price(setup.RegionId, setup.CashId, 5000m, 300m));

        Assert.Equal(HttpStatusCode.BadRequest, added.StatusCode);
    }

    [Fact]
    public async Task ThePricesStep_NeedsItsPermissions()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var setup = await SetUpAsync(admin);
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);

        using var read = await reader.GetAsync($"/api/admin/plans/{setup.PlanId}/prices");
        using var save = await SavePricesAsync(reader, setup.PlanId, Price(setup.RegionId, setup.CashId, 5000m, 300m));

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, save.StatusCode);
    }

    private sealed record Setup(Guid PlanId, Guid RegionId, Guid CashId, Guid StripeId);

    // A draft plan whose TimeLinks users sell extras, and a PKR region with Cash and Stripe attached and on.
    private async Task<Setup> SetUpAsync(HttpClient admin)
    {
        using var plan = await admin.PostAsJsonAsync("/api/admin/plans", new { name = $"Prices {Marker()}", interval = "Monthly" });
        plan.EnsureSuccessStatusCode();
        var planId = (await DataAsync(plan)).GetProperty("id").GetGuid();
        using var applications = await admin.PutAsJsonAsync($"/api/admin/plans/{planId}/applications", new
        {
            applications = new[]
            {
                new
                {
                    applicationId = Applications.TimeLinksId,
                    features = new object[]
                    {
                        new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, isEnabled = true, quantity = 10, maxAdditionalQuantity = 10, additionalQuantityStep = 5 },
                        new { applicationFeatureId = ApplicationFeatures.TimeLinksBlurScreenshotsId, isEnabled = true }
                    }
                }
            }
        });
        applications.EnsureSuccessStatusCode();

        using var region = await admin.PostAsJsonAsync("/api/admin/regions", new { name = $"Prices {Marker()}", currency = "PKR", isActive = true, isDefault = false });
        region.EnsureSuccessStatusCode();
        var regionId = (await DataAsync(region)).GetProperty("id").GetGuid();
        var stripeId = await GatewayIdAsync(BillingGateways.Stripe);
        using var attach = await admin.PostAsJsonAsync($"/api/admin/regions/{regionId}/gateways", new { gatewayId = stripeId, isEnabled = true });
        attach.EnsureSuccessStatusCode();

        return new Setup(planId, regionId, await GatewayIdAsync(BillingGateways.Cash), stripeId);
    }

    private static object Price(Guid regionId, Guid gatewayId, decimal amount, decimal usersExtra) => new
    {
        regionId, gatewayId, amount, extras = new[] { Extra(ApplicationFeatures.TimeLinksUsersId, usersExtra) }
    };

    private static object Extra(Guid applicationFeatureId, decimal amount) => new { applicationFeatureId, amount };

    private static Task<HttpResponseMessage> SavePricesAsync(HttpClient admin, Guid planId, params object[] prices)
        => admin.PutAsJsonAsync($"/api/admin/plans/{planId}/prices", new { prices });

    private static Guid PriceIdFor(JsonElement data, Guid gatewayId)
        => data.GetProperty("prices").EnumerateArray()
            .Single(price => price.GetProperty("gatewayId").GetGuid() == gatewayId && price.GetProperty("isActive").GetBoolean())
            .GetProperty("id").GetGuid();

    private async Task<Guid> GatewayIdAsync(string code)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingGateways
            .Where(gateway => gateway.Code == code).Select(gateway => gateway.Id).SingleAsync();
    }

    private async Task<Guid> DefaultRegionIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingRegions
            .Where(region => region.IsDefault).Select(region => region.Id).SingleAsync();
    }

    private async Task SetRegionActiveAsync(Guid regionId, bool isActive)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingRegions
            .Where(region => region.Id == regionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(region => region.IsActive, isActive));
    }

    private async Task PublishAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.BillingPlanVersions.Where(version => version.BillingPlanId == planId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.Status, BillingPlanVersionStatus.Published));
        await context.BillingPlans.Where(plan => plan.Id == planId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(plan => plan.IsActive, true));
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

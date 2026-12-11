using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class PlanFullSaveTests
{
    private readonly BillingApiFactory _factory;

    public PlanFullSaveTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreatingAWholePlan_SavesItsApplicationsFeaturesAndPrices_InOneRequest()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (regionId, cashId) = await RegionAndCashAsync(admin);

        using var created = await admin.PostAsJsonAsync("/api/admin/plans", Plan($"Whole {Marker()}", TimeLinks(), [Price(regionId, cashId, 5000m, 300m)]));

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var data = await DataAsync(created);
        var version = data.GetProperty("currentVersion");
        Assert.Equal("Draft", version.GetProperty("status").GetString());
        Assert.Equal(14, version.GetProperty("trialDays").GetInt32());
        var application = Assert.Single(version.GetProperty("applications").EnumerateArray());
        Assert.Equal(2, application.GetProperty("features").GetArrayLength());
        var price = Assert.Single(version.GetProperty("prices").EnumerateArray());
        Assert.Equal(5000m, price.GetProperty("amount").GetDecimal());
        var extra = Assert.Single(price.GetProperty("extras").EnumerateArray());
        Assert.Equal("Users", extra.GetProperty("featureName").GetString());
        Assert.Equal(300m, extra.GetProperty("amount").GetDecimal());

        using var check = await admin.GetAsync($"/api/admin/plans/{data.GetProperty("id").GetGuid()}/publish-check");
        Assert.True((await DataAsync(check)).GetProperty("canPublish").GetBoolean());
    }

    [Fact]
    public async Task APriceError_OnCreate_SavesNothing()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (regionId, cashId) = await RegionAndCashAsync(admin);
        var name = $"Rollback {Marker()}";

        using var created = await admin.PostAsJsonAsync("/api/admin/plans", Plan(name, TimeLinks(), [Price(regionId, cashId, 5000m, extraAmount: null)]));

        Assert.Equal(HttpStatusCode.BadRequest, created.StatusCode);
        Assert.Equal("Prices", (await ErrorsAsync(created))[0].GetProperty("key").GetString());
        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlans.AnyAsync(plan => plan.Name == name));
    }

    [Fact]
    public async Task ADraft_CanBeSavedIncomplete_AndEachSaveReplacesIt()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (regionId, cashId) = await RegionAndCashAsync(admin);
        var name = $"Draft {Marker()}";
        using var created = await admin.PostAsJsonAsync("/api/admin/plans", Plan(name, applications: null, prices: null));
        var id = (await DataAsync(created)).GetProperty("id").GetGuid();

        using var withApplications = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Plan(name, TimeLinks(), prices: null));
        var afterApplications = (await DataAsync(withApplications)).GetProperty("currentVersion");
        Assert.Single(afterApplications.GetProperty("applications").EnumerateArray());
        Assert.Empty(afterApplications.GetProperty("prices").EnumerateArray());

        using var withPrices = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Plan(name, TimeLinks(), [Price(regionId, cashId, 5000m, 300m)]));
        Assert.Single((await DataAsync(withPrices)).GetProperty("currentVersion").GetProperty("prices").EnumerateArray());

        using var emptied = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Plan(name, [], []));
        var afterEmptying = (await DataAsync(emptied)).GetProperty("currentVersion");
        Assert.Equal("Draft", afterEmptying.GetProperty("status").GetString());
        Assert.Empty(afterEmptying.GetProperty("applications").EnumerateArray());
        Assert.Empty(afterEmptying.GetProperty("prices").EnumerateArray());
    }

    [Fact]
    public async Task APublishedPlan_SentBackUnchanged_Saves_AChangedAmountReplacesThePrice_AndALeftOutPriceStays()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (regionId, cashId) = await RegionAndCashAsync(admin);
        var name = $"Published {Marker()}";
        using var created = await admin.PostAsJsonAsync("/api/admin/plans", Plan(name, TimeLinks(), [Price(regionId, cashId, 5000m, 300m)]));
        var id = (await DataAsync(created)).GetProperty("id").GetGuid();
        (await admin.PostAsJsonAsync($"/api/admin/plans/{id}/publish", new { })).EnsureSuccessStatusCode();

        using var unchanged = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Plan(name, TimeLinks(), [Price(regionId, cashId, 5000m, 300m)]));
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        Assert.Single((await DataAsync(unchanged)).GetProperty("currentVersion").GetProperty("prices").EnumerateArray());

        using var changed = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Plan(name, TimeLinks(), [Price(regionId, cashId, 6000m, 350m)]));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var prices = (await DataAsync(changed)).GetProperty("currentVersion").GetProperty("prices").EnumerateArray().ToList();
        Assert.Equal(2, prices.Count);
        var active = Assert.Single(prices, price => price.GetProperty("isActive").GetBoolean());
        var old = Assert.Single(prices, price => !price.GetProperty("isActive").GetBoolean());
        Assert.Equal(6000m, active.GetProperty("amount").GetDecimal());
        Assert.Equal(old.GetProperty("id").GetGuid(), active.GetProperty("replacedPriceId").GetGuid());
        Assert.True(old.GetProperty("isReplaced").GetBoolean());

        using var leftOut = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Plan($"{name} renamed", TimeLinks(), []));
        Assert.Equal(HttpStatusCode.OK, leftOut.StatusCode);
        var afterLeftOut = await DataAsync(leftOut);
        Assert.Equal($"{name} renamed", afterLeftOut.GetProperty("name").GetString());
        Assert.Single(afterLeftOut.GetProperty("currentVersion").GetProperty("prices").EnumerateArray(), price => price.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task APublishedPlan_RefusesChangesToItsApplicationsAndFeatures()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (regionId, cashId) = await RegionAndCashAsync(admin);
        var name = $"Locked {Marker()}";
        using var created = await admin.PostAsJsonAsync("/api/admin/plans", Plan(name, TimeLinks(), [Price(regionId, cashId, 5000m, 300m)]));
        var id = (await DataAsync(created)).GetProperty("id").GetGuid();
        (await admin.PostAsJsonAsync($"/api/admin/plans/{id}/publish", new { })).EnsureSuccessStatusCode();

        using var changed = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Plan(name, TimeLinks(usersQuantity: 20), prices: null));

        Assert.Equal(HttpStatusCode.BadRequest, changed.StatusCode);
        Assert.Equal("Applications", (await ErrorsAsync(changed))[0].GetProperty("key").GetString());
    }

    private async Task<(Guid RegionId, Guid CashId)> RegionAndCashAsync(HttpClient admin)
    {
        var regionId = await PlanPublishTests.DefaultRegionIdAsync(_factory, admin);
        using var scope = _factory.Services.CreateScope();
        var cashId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingGateways
            .Where(gateway => gateway.Code == BillingGateways.Cash).Select(gateway => gateway.Id).SingleAsync();
        return (regionId, cashId);
    }

    private static object Plan(string name, object[]? applications, object[]? prices) => new
    {
        name,
        interval = "Monthly",
        isPublic = true,
        currentVersion = new { trialDays = 14, seatBillingModel = "PerSeat", applications, prices }
    };

    private static object[] TimeLinks(int usersQuantity = 10) =>
    [
        new
        {
            applicationId = Applications.TimeLinksId,
            features = new object[]
            {
                new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, isEnabled = true, quantity = usersQuantity, maxAdditionalQuantity = 10, additionalQuantityStep = 5 },
                new { applicationFeatureId = ApplicationFeatures.TimeLinksBlurScreenshotsId, isEnabled = true }
            }
        }
    ];

    private static object Price(Guid regionId, Guid gatewayId, decimal amount, decimal? extraAmount) => new
    {
        regionId,
        gatewayId,
        amount,
        extras = extraAmount == null
            ? Array.Empty<object>()
            : [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, amount = extraAmount.Value }]
    };

    private static string Marker() => Guid.NewGuid().ToString("N")[..10];

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }

    private static async Task<List<JsonElement>> ErrorsAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors").EnumerateArray().Select(error => error.Clone()).ToList();
    }
}

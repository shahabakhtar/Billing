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
public class PlanApplicationsTests
{
    private readonly BillingApiFactory _factory;

    public PlanApplicationsTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TheCatalog_ListsActiveApplications_WithTheirFeatures()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.GetAsync("/api/admin/plans/catalog");

        var timeLinks = (await DataAsync(response)).EnumerateArray()
            .Single(application => application.GetProperty("id").GetGuid() == Applications.TimeLinksId);
        var users = timeLinks.GetProperty("features").EnumerateArray()
            .Single(feature => feature.GetProperty("id").GetGuid() == ApplicationFeatures.TimeLinksUsersId);
        Assert.True(users.GetProperty("isMandatory").GetBoolean());
        Assert.True(users.GetProperty("isUsers").GetBoolean());
        Assert.Equal("Quota", users.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task SavingTheStep_StoresApplicationsInOrder_AndReadsThemBack()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);

        using var response = await admin.PutAsJsonAsync($"/api/admin/plans/{id}/applications", new
        {
            applications = new object[]
            {
                TimeLinks(Users(ApplicationFeatures.TimeLinksUsersId, quantity: 10, maxExtra: 10, step: 5), Blur()),
                new { applicationId = Applications.SuitesId, features = new[] { Users(ApplicationFeatures.SuitesUsersId, quantity: 1) } }
            }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var applications = (await DataAsync(response)).GetProperty("applications").EnumerateArray().ToList();
        Assert.Equal([Applications.TimeLinksId, Applications.SuitesId], applications.Select(application => application.GetProperty("applicationId").GetGuid()));
        var users = applications[0].GetProperty("features").EnumerateArray()
            .Single(feature => feature.GetProperty("applicationFeatureId").GetGuid() == ApplicationFeatures.TimeLinksUsersId);
        Assert.Equal(10, users.GetProperty("quantity").GetInt32());
        Assert.Equal(10, users.GetProperty("maxAdditionalQuantity").GetInt32());
        Assert.Equal(5, users.GetProperty("additionalQuantityStep").GetInt32());
    }

    [Fact]
    public async Task SavingAgain_ReplacesTheStep_AndDropsExtraPricesOfRemovedFeatures()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);
        await SaveAsync(admin, id, TimeLinks(Users(ApplicationFeatures.TimeLinksUsersId, quantity: 10, maxExtra: 10)));
        var priceId = await AddCashPriceWithUsersExtraAsync(id);

        using var response = await admin.PutAsJsonAsync($"/api/admin/plans/{id}/applications", new
        {
            applications = new[] { TimeLinks(Users(ApplicationFeatures.TimeLinksUsersId, quantity: 10)) }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanPriceFeatureExtras
            .AnyAsync(extra => extra.BillingPlanPriceId == priceId));
    }

    [Fact]
    public async Task LeavingOutAMandatoryFeature_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);

        using var response = await SaveAsync(admin, id, TimeLinks(Blur()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Applications", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task AChildFeature_NeedsItsParent()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);
        var users = Users(ApplicationFeatures.SuitesUsersId, 10);
        var client = new { applicationFeatureId = ApplicationFeatures.SuitesClientManagementId, isEnabled = true };
        var projects = new { applicationFeatureId = ApplicationFeatures.SuitesProjectsId, isEnabled = true, quantity = 20 };

        using var alone = await SaveAsync(admin, id, new { applicationId = Applications.SuitesId, features = new object[] { users, client } });
        using var together = await SaveAsync(admin, id, new { applicationId = Applications.SuitesId, features = new object[] { users, projects, client } });

        Assert.Equal(HttpStatusCode.BadRequest, alone.StatusCode);
        Assert.Contains("needs Projects", (await FirstErrorAsync(alone)).GetProperty("message").GetString());
        together.EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData(true, null, 0, true)]
    [InlineData(true, 10, 0, false)]
    [InlineData(false, null, 0, false)]
    [InlineData(false, 0, 0, false)]
    [InlineData(false, 5, 7, false)]
    [InlineData(false, 5, 6, true)]
    public async Task TheUsersFeature_FollowsTheQuantityRules(bool isUnlimited, int? quantity, int maxExtra, bool allowed)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);

        using var response = await SaveAsync(admin, id, TimeLinks(new
        {
            applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, isEnabled = true, isUnlimited, quantity,
            maxAdditionalQuantity = maxExtra, additionalQuantityStep = 2
        }));

        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnOnOffFeature_TakesNoNumbers()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);

        using var response = await SaveAsync(admin, id, TimeLinks(
            Users(ApplicationFeatures.TimeLinksUsersId, quantity: 5),
            new { applicationFeatureId = ApplicationFeatures.TimeLinksBlurScreenshotsId, isEnabled = true, quantity = 3 }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AFeatureOfAnotherApplication_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);

        using var response = await SaveAsync(admin, id, TimeLinks(
            Users(ApplicationFeatures.TimeLinksUsersId, quantity: 5), Users(ApplicationFeatures.SuitesUsersId, quantity: 5)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task APublishedPlan_IsLocked()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var version = await context.BillingPlanVersions.SingleAsync(entity => entity.BillingPlanId == id);
            version.Status = BillingPlanVersionStatus.Published;
            await context.SaveChangesAsync();
        }

        using var response = await SaveAsync(admin, id, TimeLinks(Users(ApplicationFeatures.TimeLinksUsersId, quantity: 5)));
        using var seatModel = await admin.PutAsJsonAsync($"/api/admin/plans/{id}",
            new { name = $"Locked {Marker()}", interval = "Monthly", currentVersion = new { seatBillingModel = "SeatBundle" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, seatModel.StatusCode);
        Assert.Equal("SeatBillingModel", (await FirstErrorAsync(seatModel)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task TheStep_NeedsItsPermissions()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreatePlanAsync(admin);
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);

        using var read = await reader.GetAsync($"/api/admin/plans/{id}/applications");
        using var catalog = await reader.GetAsync("/api/admin/plans/catalog");
        using var save = await SaveAsync(reader, id, TimeLinks(Users(ApplicationFeatures.TimeLinksUsersId, quantity: 5)));

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, save.StatusCode);
    }

    private static object TimeLinks(params object[] features) => new { applicationId = Applications.TimeLinksId, features };

    private static object Users(Guid featureId, int quantity, int maxExtra = 0, int step = 1) => new
    {
        applicationFeatureId = featureId, isEnabled = true, quantity, maxAdditionalQuantity = maxExtra, additionalQuantityStep = step
    };

    private static object Blur() => new { applicationFeatureId = ApplicationFeatures.TimeLinksBlurScreenshotsId, isEnabled = true };

    private static Task<HttpResponseMessage> SaveAsync(HttpClient admin, Guid id, params object[] applications)
        => admin.PutAsJsonAsync($"/api/admin/plans/{id}/applications", new { applications });

    private static async Task<Guid> CreatePlanAsync(HttpClient admin)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/plans", new { name = $"Steps {Marker()}", interval = "Monthly" });
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    // A Cash price in a fresh region with an extra price for the TimeLinks users feature.
    private async Task<Guid> AddCashPriceWithUsersExtraAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var version = await context.BillingPlanVersions.SingleAsync(entity => entity.BillingPlanId == planId);
        var feature = await context.BillingPlanFeatures.SingleAsync(entity =>
            entity.PlanApplication.BillingPlanVersionId == version.Id && entity.ApplicationFeatureId == ApplicationFeatures.TimeLinksUsersId);
        var cashId = await context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Cash).Select(gateway => gateway.Id).SingleAsync();
        var regionId = Guid.NewGuid();
        var price = new BillingPlanPrice
        {
            Id = Guid.NewGuid(), BillingPlanVersionId = version.Id, BillingGatewayId = cashId, Currency = Currency.PKR, Amount = 5000m,
            CreatedAt = DateTime.UtcNow,
            Region = new BillingRegion { Id = regionId, Code = $"R{regionId:N}"[..10], Name = $"Steps {regionId:N}", Currency = Currency.PKR },
            FeatureExtras = [new BillingPlanPriceFeatureExtra { Id = Guid.NewGuid(), BillingPlanFeatureId = feature.Id, ExtraPackAmount = 300m }]
        };
        context.BillingPlanPrices.Add(price);
        await context.SaveChangesAsync();
        return price.Id;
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

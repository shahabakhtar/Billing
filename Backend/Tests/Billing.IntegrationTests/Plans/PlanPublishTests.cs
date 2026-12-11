using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class PlanPublishTests
{
    private readonly BillingApiFactory _factory;

    public PlanPublishTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ACompleteDraft_Publishes_GoesOnSale_AndLocksItsSteps()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin);

        using var check = await admin.GetAsync($"/api/admin/plans/{plan.Id}/publish-check");
        Assert.True((await DataAsync(check)).GetProperty("canPublish").GetBoolean());

        using var published = await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { });
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.True((await DataAsync(published)).GetProperty("isActive").GetBoolean());

        var version = await VersionAsync(plan.Id);
        Assert.Equal(BillingPlanVersionStatus.Published, version.Status);
        Assert.NotNull(version.PublishedAt);

        using var applications = await admin.PutAsJsonAsync($"/api/admin/plans/{plan.Id}/applications", new { applications = Array.Empty<object>() });
        using var prices = await admin.PutAsJsonAsync($"/api/admin/plans/{plan.Id}/prices", new { prices = Array.Empty<object>() });
        using var again = await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { });
        Assert.Equal(HttpStatusCode.BadRequest, applications.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, prices.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task AnEmptyDraft_IsRefused_WithEveryProblemAndItsStep()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePlanAsync(admin);

        using var check = await admin.GetAsync($"/api/admin/plans/{planId}/publish-check");
        using var publish = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/publish", new { });

        var data = await DataAsync(check);
        Assert.False(data.GetProperty("canPublish").GetBoolean());
        var steps = data.GetProperty("problems").EnumerateArray().Select(problem => problem.GetProperty("step").GetString()).ToList();
        Assert.Contains("Applications", steps);
        Assert.Contains("Prices", steps);

        Assert.Equal(HttpStatusCode.BadRequest, publish.StatusCode);
        var keys = (await ErrorsAsync(publish)).Select(error => error.GetProperty("key").GetString()).ToList();
        Assert.Equal(steps, keys);
        Assert.Equal(BillingPlanVersionStatus.Draft, (await VersionAsync(planId)).Status);
    }

    [Fact]
    public async Task AFeatureThatStartedSellingExtras_NeedsItsExtraPrice()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin, usersMaxExtra: 0);
        (await SaveApplicationsAsync(admin, plan.Id, usersMaxExtra: 10)).EnsureSuccessStatusCode();

        using var check = await admin.GetAsync($"/api/admin/plans/{plan.Id}/publish-check");

        var problem = Assert.Single((await DataAsync(check)).GetProperty("problems").EnumerateArray());
        Assert.Equal("Prices", problem.GetProperty("step").GetString());
        Assert.Contains("extra Users price in TimeLinks", problem.GetProperty("message").GetString());
    }

    [Fact]
    public async Task AMissingMandatoryFeature_IsAProblem()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin);
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanFeatures
                .Where(feature => feature.PlanApplication.Version.BillingPlanId == plan.Id && feature.ApplicationFeatureId == ApplicationFeatures.TimeLinksUsersId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(feature => feature.IsEnabled, false));
        }

        using var check = await admin.GetAsync($"/api/admin/plans/{plan.Id}/publish-check");

        var messages = (await DataAsync(check)).GetProperty("problems").EnumerateArray().Select(problem => problem.GetProperty("message").GetString()).ToList();
        Assert.Contains(messages, message => message!.Contains("is required in every plan that includes TimeLinks"));
    }

    [Fact]
    public async Task APriceInASwitchedOffRegion_IsOnlyAWarning()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin);
        using var region = await admin.PostAsJsonAsync("/api/admin/regions", new { name = $"Publish {Marker()}", currency = "PKR", isActive = true, isDefault = false });
        var regionId = (await DataAsync(region)).GetProperty("id").GetGuid();
        (await SavePricesAsync(admin, plan.Id, (plan.DefaultRegionId, plan.CashId), (regionId, plan.CashId))).EnsureSuccessStatusCode();
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingRegions.Where(entity => entity.Id == regionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(entity => entity.IsActive, false));
        }

        using var check = await admin.GetAsync($"/api/admin/plans/{plan.Id}/publish-check");

        var data = await DataAsync(check);
        Assert.True(data.GetProperty("canPublish").GetBoolean());
        Assert.Contains("is switched off", Assert.Single(data.GetProperty("warnings").EnumerateArray()).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Scheduling_NeedsAFutureTimeWithinAYear_AndACompletePlan_AndCanBeCancelled()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin);
        var emptyId = await CreatePlanAsync(admin);

        using var past = await ScheduleAsync(admin, plan.Id, DateTime.UtcNow.AddMinutes(-1));
        using var tooFar = await ScheduleAsync(admin, plan.Id, DateTime.UtcNow.AddYears(1).AddDays(1));
        using var incomplete = await ScheduleAsync(admin, emptyId, DateTime.UtcNow.AddDays(1));
        var at = DateTime.UtcNow.AddDays(2);
        using var scheduled = await ScheduleAsync(admin, plan.Id, at);

        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooFar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, scheduled.StatusCode);
        var data = await DataAsync(scheduled);
        Assert.Equal(at, data.GetProperty("publishScheduledAt").GetDateTime(), TimeSpan.FromSeconds(1));
        Assert.False(string.IsNullOrEmpty(data.GetProperty("publishScheduledByName").GetString()));

        using var cancelled = await admin.DeleteAsync($"/api/admin/plans/{plan.Id}/publish-schedule");
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var afterCancel = await DataAsync(cancelled);
        Assert.True(!afterCancel.TryGetProperty("publishScheduledAt", out var scheduledAfterCancel) || scheduledAfterCancel.ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task TheJob_PublishesAPlanWhoseTimeHasCome()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin);
        (await ScheduleAsync(admin, plan.Id, DateTime.UtcNow.AddDays(1))).EnsureSuccessStatusCode();
        await MoveScheduleIntoThePastAsync(plan.Id);

        var published = await RunJobAsync();

        Assert.True(published >= 1);
        var version = await VersionAsync(plan.Id);
        Assert.Equal(BillingPlanVersionStatus.Published, version.Status);
        Assert.Null(version.PublishScheduledAt);
    }

    [Fact]
    public async Task TheJob_LeavesAPlanThatBecameIncompleteAsADraft_ClearsTheSchedule_AndEmailsTheAdmin()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin);
        (await ScheduleAsync(admin, plan.Id, DateTime.UtcNow.AddDays(1))).EnsureSuccessStatusCode();
        (await SavePricesAsync(admin, plan.Id)).EnsureSuccessStatusCode();
        await MoveScheduleIntoThePastAsync(plan.Id);

        await RunJobAsync();

        var version = await VersionAsync(plan.Id);
        Assert.Equal(BillingPlanVersionStatus.Draft, version.Status);
        Assert.Null(version.PublishScheduledAt);
        Assert.Null(version.PublishScheduledBy);
        Assert.Contains("default region", version.PublishFailedReason);
        using var scope = _factory.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages
            .AnyAsync(message => message.ToEmail == TestSettings.AdminEmail && message.Subject == $"{plan.Name} wasn't published"));
    }

    [Fact]
    public async Task Publishing_NeedsItsPermission_AndTheLoadedVersion()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await CreateCompletePlanAsync(_factory, admin);
        var editor = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansUpdate);

        using var forbidden = await editor.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { });
        using var stale = await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { rowVersion = 1u });

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, stale.StatusCode);
        Assert.Equal("RowVersion", (await ErrorsAsync(stale))[0].GetProperty("key").GetString());
    }

    internal sealed record Plan(Guid Id, string Name, Guid DefaultRegionId, Guid CashId);

    // A draft with TimeLinks (users and blur) and a Cash price in the default region.
    internal static async Task<Plan> CreateCompletePlanAsync(BillingApiFactory factory, HttpClient admin, int usersMaxExtra = 10)
    {
        var name = $"Publish {Marker()}";
        using var created = await admin.PostAsJsonAsync("/api/admin/plans", new { name, interval = "Monthly" });
        created.EnsureSuccessStatusCode();
        var id = (await DataAsync(created)).GetProperty("id").GetGuid();
        (await SaveApplicationsAsync(admin, id, usersMaxExtra)).EnsureSuccessStatusCode();

        var defaultRegionId = await DefaultRegionIdAsync(factory, admin);
        using var scope = factory.Services.CreateScope();
        var cashId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingGateways
            .Where(gateway => gateway.Code == BillingGateways.Cash).Select(gateway => gateway.Id).SingleAsync();
        var plan = new Plan(id, name, defaultRegionId, cashId);
        (await SavePricesAsync(admin, id, usersMaxExtra > 0, (defaultRegionId, cashId))).EnsureSuccessStatusCode();
        return plan;
    }

    // A fresh database has no regions; the first region created becomes the default.
    internal static async Task<Guid> DefaultRegionIdAsync(BillingApiFactory factory, HttpClient admin)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var existing = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingRegions
                .Where(region => region.IsDefault).Select(region => (Guid?)region.Id).SingleOrDefaultAsync();
            if (existing != null)
                return existing.Value;
        }

        using var created = await admin.PostAsJsonAsync("/api/admin/regions", new { name = $"Default {Marker()}", currency = "PKR", isActive = true, isDefault = true });
        created.EnsureSuccessStatusCode();
        return (await DataAsync(created)).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreatePlanAsync(HttpClient admin)
    {
        using var created = await admin.PostAsJsonAsync("/api/admin/plans", new { name = $"Empty {Marker()}", interval = "Monthly" });
        created.EnsureSuccessStatusCode();
        return (await DataAsync(created)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> SaveApplicationsAsync(HttpClient admin, Guid planId, int usersMaxExtra)
        => admin.PutAsJsonAsync($"/api/admin/plans/{planId}/applications", new
        {
            applications = new[]
            {
                new
                {
                    applicationId = Applications.TimeLinksId,
                    features = new object[]
                    {
                        new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, isEnabled = true, quantity = 10, maxAdditionalQuantity = usersMaxExtra, additionalQuantityStep = 5 },
                        new { applicationFeatureId = ApplicationFeatures.TimeLinksBlurScreenshotsId, isEnabled = true }
                    }
                }
            }
        });

    private static Task<HttpResponseMessage> SavePricesAsync(HttpClient admin, Guid planId, params (Guid RegionId, Guid GatewayId)[] prices)
        => SavePricesAsync(admin, planId, withUsersExtra: true, prices);

    private static Task<HttpResponseMessage> SavePricesAsync(HttpClient admin, Guid planId, bool withUsersExtra, params (Guid RegionId, Guid GatewayId)[] prices)
        => admin.PutAsJsonAsync($"/api/admin/plans/{planId}/prices", new
        {
            prices = prices.Select(price => new
            {
                regionId = price.RegionId,
                gatewayId = price.GatewayId,
                amount = 5000m,
                extras = withUsersExtra
                    ? new object[] { new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, amount = 300m } }
                    : []
            })
        });

    private static Task<HttpResponseMessage> ScheduleAsync(HttpClient admin, Guid planId, DateTime publishAt)
        => admin.PutAsJsonAsync($"/api/admin/plans/{planId}/publish-schedule", new { publishAt });

    private async Task MoveScheduleIntoThePastAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanVersions
            .Where(version => version.BillingPlanId == planId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.PublishScheduledAt, DateTime.UtcNow.AddMinutes(-1)));
    }

    private async Task<int> RunJobAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PlanPublishService>().PublishScheduledPlans();
    }

    private async Task<BillingPlanVersion> VersionAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanVersions.AsNoTracking()
            .SingleAsync(version => version.BillingPlanId == planId);
    }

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

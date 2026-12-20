using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Regions;
using Billing.WebApi.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.IntegrationTests.Products;

[Collection(ApiCollection.Name)]
public class AdminApplicationTests
{
    private readonly BillingApiFactory _factory;

    public AdminApplicationTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TheList_IsPagedAndSearchable_WithFeatureCounts()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (application, features) = await SeedApplicationAsync();
        await DisableInDatabaseAsync(features[1], DateTime.UtcNow.AddHours(1));
        await DisableInDatabaseAsync(features[2], DateTime.UtcNow.AddHours(-1));

        using var firstPage = await admin.PostAsJsonAsync("/api/admin/applications/list", new { pageNumber = 1, pageSize = 2 });
        using var search = await admin.PostAsJsonAsync("/api/admin/applications/list", new { searchTerm = application.Code.ToUpperInvariant() });

        Assert.Equal(2, (await DataAsync(firstPage)).GetProperty("items").GetArrayLength());
        var row = Assert.Single((await DataAsync(search)).GetProperty("items").EnumerateArray());
        Assert.Equal(application.Name, row.GetProperty("name").GetString());
        Assert.Equal(3, row.GetProperty("featureCount").GetInt32());
        Assert.Equal(1, row.GetProperty("disabledFeatureCount").GetInt32());
    }

    [Fact]
    public async Task TimeLinks_ListsItsOptionalFeatures_AfterUsers()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.GetAsync($"/api/admin/applications/{Applications.TimeLinksId}");

        // Plan tests add test features to TimeLinks; only the ones defined in code are checked.
        var inCode = ApplicationFeatures.FeatureSet().Select(feature => feature.Id).ToHashSet();
        var features = (await DataAsync(response)).GetProperty("features").EnumerateArray()
            .Where(feature => inCode.Contains(feature.GetProperty("id").GetGuid()))
            .ToArray();
        Assert.Equal(
            [
                ApplicationFeatures.UsersCode,
                ApplicationFeatures.BlurScreenshotsCode,
                ApplicationFeatures.AiDaySummaryCode,
                ApplicationFeatures.RetentionPeriodCode,
                ApplicationFeatures.ClientManagementCode,
                ApplicationFeatures.ProjectManagementCode
            ],
            features.Select(feature => feature.GetProperty("code").GetString()!).ToArray());
        Assert.All(features.Skip(1), feature =>
        {
            Assert.Equal("Boolean", feature.GetProperty("kind").GetString());
            Assert.False(feature.GetProperty("isMandatory").GetBoolean());
            Assert.False(feature.GetProperty("isDisabled").GetBoolean());
        });
    }

    [Fact]
    public async Task Details_ListTheFeaturesInOrder()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var suites = await admin.GetAsync($"/api/admin/applications/{Applications.SuitesId}");
        using var missing = await admin.GetAsync($"/api/admin/applications/{Guid.NewGuid()}");

        var users = (await DataAsync(suites)).GetProperty("features").EnumerateArray()
            .Single(feature => feature.GetProperty("code").GetString() == ApplicationFeatures.UsersCode);
        Assert.True(users.GetProperty("isMandatory").GetBoolean());
        Assert.Equal("Quota", users.GetProperty("kind").GetString());
        Assert.False(users.GetProperty("isDisabled").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task AFeature_IsDisabledWithAReason_AndEnabledAgain_AndEveryChangeIsLogged()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (application, features) = await SeedApplicationAsync();
        var export = features[1];
        var until = DateTime.UtcNow.AddDays(1);

        using var disabled = await DisableAsync(admin, application.Id, export.Id, new { reason = "Maintenance", message = "  Back at 18:00.  ", until });
        var feature = FeatureIn(await DataAsync(disabled), export.Id);
        Assert.True(feature.GetProperty("isDisabled").GetBoolean());
        Assert.Equal("Maintenance", feature.GetProperty("disabledReason").GetString());
        Assert.Equal("Back at 18:00.", feature.GetProperty("disabledMessage").GetString());
        Assert.False(string.IsNullOrWhiteSpace(feature.GetProperty("disabledByName").GetString()));

        using var enabled = await admin.PutAsync(FeatureUrl(application.Id, export.Id, "enable"), null);
        using var again = await admin.PutAsync(FeatureUrl(application.Id, export.Id, "enable"), null);
        using var history = await admin.GetAsync(FeatureUrl(application.Id, export.Id, "history"));

        feature = FeatureIn(await DataAsync(enabled), export.Id);
        Assert.False(feature.GetProperty("isDisabled").GetBoolean());
        Assert.True(IsEmpty(feature, "disabledReason"));
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        var changes = (await DataAsync(history)).EnumerateArray().ToList();
        Assert.Equal(["Enabled", "Disabled"], changes.Select(change => change.GetProperty("change").GetString()));
        Assert.Equal("Back at 18:00.", changes[1].GetProperty("message").GetString());
        Assert.Equal("Maintenance", changes[1].GetProperty("reason").GetString());
        Assert.False(string.IsNullOrWhiteSpace(changes[0].GetProperty("changedByName").GetString()));
    }

    [Fact]
    public async Task ADisable_EndsByItselfOnceItsTimeHasPassed()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (application, features) = await SeedApplicationAsync();
        await DisableInDatabaseAsync(features[1], DateTime.UtcNow.AddMinutes(-1));

        using var details = await admin.GetAsync($"/api/admin/applications/{application.Id}");

        var feature = FeatureIn(await DataAsync(details), features[1].Id);
        Assert.False(feature.GetProperty("isDisabled").GetBoolean());
        Assert.True(IsEmpty(feature, "disabledUntil"));
    }

    [Fact]
    public async Task TheJob_EnablesAFeatureWhoseEndTimeHasPassed_AndLogsItAsAutomatic()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (application, features) = await SeedApplicationAsync();
        var until = DateTime.UtcNow.AddMinutes(-1);
        await DisableInDatabaseAsync(features[1], until);
        await DisableInDatabaseAsync(features[2], DateTime.UtcNow.AddHours(1));

        await RunJobAsync();
        await RunJobAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var expired = await context.ApplicationFeatures.AsNoTracking().SingleAsync(item => item.Id == features[1].Id);
            var running = await context.ApplicationFeatures.AsNoTracking().SingleAsync(item => item.Id == features[2].Id);
            Assert.False(expired.IsDisabled);
            Assert.Null(expired.DisabledReason);
            Assert.Null(expired.DisabledUntil);
            Assert.True(running.IsDisabled);
        }

        using var history = await admin.GetAsync(FeatureUrl(application.Id, features[1].Id, "history"));
        var entry = Assert.Single((await DataAsync(history)).EnumerateArray());
        Assert.Equal("EnabledAutomatically", entry.GetProperty("change").GetString());
        Assert.True(IsEmpty(entry, "changedByName"));
        Assert.Equal(until, entry.GetProperty("changedAt").GetDateTime(), TimeSpan.FromMilliseconds(1));
        using var otherHistory = await admin.GetAsync(FeatureUrl(application.Id, features[2].Id, "history"));
        Assert.Empty((await DataAsync(otherHistory)).EnumerateArray());
    }

    [Fact]
    public async Task ADeprecatedFeature_HasNoEndTime()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (application, features) = await SeedApplicationAsync();

        using var withEnd = await DisableAsync(admin, application.Id, features[1].Id, new { reason = "Deprecated", until = DateTime.UtcNow.AddDays(1) });
        using var withoutEnd = await DisableAsync(admin, application.Id, features[1].Id, new { reason = "Deprecated" });
        using var changedToEnd = await DisableAsync(admin, application.Id, features[1].Id, new { reason = "Deprecated", until = DateTime.UtcNow.AddDays(1) });
        using var anotherReasonWithEnd = await DisableAsync(admin, application.Id, features[1].Id, new { reason = "Maintenance", until = DateTime.UtcNow.AddDays(1) });

        Assert.Equal("Until", await ErrorKeyAsync(withEnd));
        Assert.Equal(HttpStatusCode.OK, withoutEnd.StatusCode);
        Assert.Equal("Until", await ErrorKeyAsync(changedToEnd));
        Assert.Equal(HttpStatusCode.OK, anotherReasonWithEnd.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await context.ApplicationFeatures.SingleAsync(item => item.Id == features[2].Id);
        stored.IsDisabled = true;
        stored.DisabledReason = FeatureDisabledReason.Deprecated;
        stored.DisabledUntil = DateTime.UtcNow.AddDays(1);
        stored.DisabledAt = DateTime.UtcNow;
        stored.DisabledBy = Guid.NewGuid();
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task TheDatabase_RefusesAnAdminChangeWithoutAnAdmin()
    {
        var (_, features) = await SeedApplicationAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.ApplicationFeatureHistory.Add(new ApplicationFeatureHistory
        {
            Id = Guid.NewGuid(), ApplicationFeatureId = features[1].Id, Change = ApplicationFeatureChange.Enabled, ChangedAt = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task TheReasonMessageAndEndTime_AreChecked()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (application, features) = await SeedApplicationAsync();

        using var noReason = await DisableAsync(admin, application.Id, features[1].Id, new { message = "x" });
        using var otherWithoutMessage = await DisableAsync(admin, application.Id, features[1].Id, new { reason = "Other", message = "  " });
        using var tooLong = await DisableAsync(admin, application.Id, features[1].Id, new { reason = "Incident", message = new string('a', 501) });
        using var past = await DisableAsync(admin, application.Id, features[1].Id, new { reason = "Incident", until = DateTime.UtcNow.AddMinutes(-5) });
        using var otherWithMessage = await DisableAsync(admin, application.Id, features[2].Id, new { reason = "Other", message = "Moving to a new provider." });

        Assert.Equal("Reason", await ErrorKeyAsync(noReason));
        Assert.Equal("Message", await ErrorKeyAsync(otherWithoutMessage));
        Assert.Equal("Message", await ErrorKeyAsync(tooLong));
        Assert.Equal("Until", await ErrorKeyAsync(past));
        Assert.Equal(HttpStatusCode.OK, otherWithMessage.StatusCode);
    }

    [Fact]
    public async Task AMandatoryFeature_CantBeDisabled()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (application, features) = await SeedApplicationAsync();

        using var disable = await DisableAsync(admin, application.Id, features[0].Id, new { reason = "Incident" });

        Assert.Equal(HttpStatusCode.BadRequest, disable.StatusCode);
        using var history = await admin.GetAsync(FeatureUrl(application.Id, features[0].Id, "history"));
        Assert.Equal(0, (await DataAsync(history)).GetArrayLength());
    }

    [Fact]
    public async Task AFeatureOfAnInactiveApplication_CantBeDisabled_AndAFeatureOfAnotherApplicationIsNotFound()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var (inactive, inactiveFeatures) = await SeedApplicationAsync(isActive: false);
        var (other, _) = await SeedApplicationAsync();

        using var refused = await DisableAsync(admin, inactive.Id, inactiveFeatures[1].Id, new { reason = "Incident" });
        using var wrongApplication = await DisableAsync(admin, other.Id, inactiveFeatures[1].Id, new { reason = "Incident" });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongApplication.StatusCode);
    }

    [Fact]
    public async Task EachActionNeedsItsOwnPermission()
    {
        var (application, features) = await SeedApplicationAsync();
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.ApplicationsRead);
        var disabler = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.ApplicationFeaturesDisable);
        var plans = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);
        var feature = features[1].Id;

        using var readList = await reader.PostAsJsonAsync("/api/admin/applications/list", new { });
        using var readerDisable = await DisableAsync(reader, application.Id, feature, new { reason = "Incident" });
        using var disablerDisable = await DisableAsync(disabler, application.Id, feature, new { reason = "Incident" });
        using var disablerEnable = await disabler.PutAsync(FeatureUrl(application.Id, feature, "enable"), null);
        using var plansList = await plans.PostAsJsonAsync("/api/admin/applications/list", new { });

        Assert.Equal(HttpStatusCode.OK, readList.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerDisable.StatusCode);
        Assert.Equal(HttpStatusCode.OK, disablerDisable.StatusCode);
        Assert.Equal(HttpStatusCode.OK, disablerEnable.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, plansList.StatusCode);
    }

    [Fact]
    public async Task TheSeeder_NeverDeletes_AndNeverChangesWhetherAFeatureIsDisabled()
    {
        var (notInCode, notInCodeFeatures) = await SeedApplicationAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = await context.ApplicationFeatures.SingleAsync(feature => feature.Id == ApplicationFeatures.MattermostUsersId);
            var mattermost = await context.Applications.SingleAsync(application => application.Id == Applications.MattermostId);
            users.Name = "Renamed by hand";
            users.IsDisabled = true;
            users.DisabledReason = FeatureDisabledReason.Incident;
            users.DisabledAt = DateTime.UtcNow;
            users.DisabledBy = Guid.NewGuid();
            mattermost.IsActive = false;
            await context.SaveChangesAsync();
        }

        try
        {
            using (var scope = _factory.Services.CreateScope())
                ApplicationsSeeder.Seed(scope.ServiceProvider.GetRequiredService<AppDbContext>());

            using var check = _factory.Services.CreateScope();
            var context = check.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = await context.ApplicationFeatures.AsNoTracking().SingleAsync(feature => feature.Id == ApplicationFeatures.MattermostUsersId);
            Assert.Equal("Users", users.Name);
            Assert.True(users.IsDisabled);
            Assert.True((await context.Applications.AsNoTracking().SingleAsync(application => application.Id == Applications.MattermostId)).IsActive);
            Assert.True(await context.Applications.AnyAsync(application => application.Id == notInCode.Id));
            Assert.True(await context.ApplicationFeatures.AnyAsync(feature => feature.Id == notInCodeFeatures[1].Id));
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = await context.ApplicationFeatures.SingleAsync(feature => feature.Id == ApplicationFeatures.MattermostUsersId);
            users.IsDisabled = false;
            users.DisabledReason = null;
            users.DisabledAt = null;
            users.DisabledBy = null;
            (await context.Applications.SingleAsync(application => application.Id == Applications.MattermostId)).IsActive = true;
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task TheDatabase_RefusesADisabledFeatureWithoutAReason()
    {
        var (_, features) = await SeedApplicationAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var feature = await context.ApplicationFeatures.SingleAsync(item => item.Id == features[1].Id);
        feature.IsDisabled = true;
        feature.DisabledAt = DateTime.UtcNow;
        feature.DisabledBy = Guid.NewGuid();

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    private async Task<(ProductApplication Application, ApplicationFeature[] Features)> SeedApplicationAsync(bool isActive = true)
    {
        var marker = Guid.NewGuid().ToString("N")[..10];
        var application = new ProductApplication
        {
            Id = Guid.NewGuid(), Code = $"app{marker}", Name = $"App {marker}", Description = "Test application.", IsActive = isActive, SortOrder = 99
        };
        ApplicationFeature Feature(string code, string name, bool mandatory, int order) => new()
        {
            Id = Guid.NewGuid(), ApplicationId = application.Id, Code = code, Name = name, Description = name,
            Kind = mandatory ? FeatureKind.Quota : FeatureKind.Boolean, UnitLabel = mandatory ? "user" : string.Empty,
            IsMandatory = mandatory, SortOrder = order
        };
        var features = new[] { Feature("users", "Users", true, 0), Feature("export", "Export", false, 1), Feature("reports", "Reports", false, 2) };

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Applications.Add(application);
        context.ApplicationFeatures.AddRange(features);
        await context.SaveChangesAsync();
        return (application, features);
    }

    private async Task DisableInDatabaseAsync(ApplicationFeature feature, DateTime until)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await context.ApplicationFeatures.SingleAsync(item => item.Id == feature.Id);
        stored.IsDisabled = true;
        stored.DisabledReason = FeatureDisabledReason.Incident;
        stored.DisabledUntil = until;
        stored.DisabledAt = DateTime.UtcNow.AddHours(-2);
        stored.DisabledBy = Guid.NewGuid();
        await context.SaveChangesAsync();
    }

    private async Task RunJobAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationService>().EnableExpiredFeatures();
    }

    private static string FeatureUrl(Guid applicationId, Guid featureId, string action)
        => $"/api/admin/applications/{applicationId}/features/{featureId}/{action}";

    private static Task<HttpResponseMessage> DisableAsync(HttpClient client, Guid applicationId, Guid featureId, object body)
        => client.PutAsJsonAsync(FeatureUrl(applicationId, featureId, "disable"), body);

    private static JsonElement FeatureIn(JsonElement details, Guid featureId)
        => details.GetProperty("features").EnumerateArray().Single(feature => feature.GetProperty("id").GetGuid() == featureId);

    private static bool IsEmpty(JsonElement element, string property)
        => !element.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null;

    private static async Task<string?> ErrorKeyAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].GetProperty("key").GetString();
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }
}

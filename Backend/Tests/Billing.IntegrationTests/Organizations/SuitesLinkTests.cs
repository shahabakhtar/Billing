using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

// The plan includes 10 users and sells up to 5 more in one pack. It includes 3 projects and sells no more. Boards are not in it.
[Collection(ApiCollection.Name)]
public class SuitesLinkTests
{
    private readonly BillingApiFactory _factory;

    public SuitesLinkTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Searching_ListsSuitesOrganizations_AndShowsWhichAreLinkedElsewhere()
    {
        var word = UniqueWord();
        var other = await SuitesUsageRenewalTests.DueOrganizationAsync(_factory);
        var free = AddSuitesOrganization($"{word} Free");
        AddSuitesOrganization($"{word} Taken", id: other.ToString());
        var (admin, organizationId) = await UnlinkedOrganizationAsync();

        var data = await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}/suites/organizations?search={word}"));

        var items = data.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, data.GetProperty("totalItems").GetInt32());
        var freeItem = items.Single(item => item.GetProperty("id").GetString() == free);
        Assert.False(freeItem.TryGetProperty("linkedOrganizationId", out var linkedTo) && linkedTo.ValueKind != JsonValueKind.Null);
        var takenItem = items.Single(item => item.GetProperty("id").GetString() == other.ToString());
        Assert.Equal(other, takenItem.GetProperty("linkedOrganizationId").GetGuid());
        Assert.Equal("Suites Co", takenItem.GetProperty("linkedOrganizationName").GetString());
    }

    [Fact]
    public async Task Usage_ComparesEveryReportedFeatureWithThePlan()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Usage Ltd");
        SetUsage(suitesId, users: 12, projects: 3, boards: 7);

        var data = await DataAsync(await admin.GetAsync(UsagePath(organizationId, suitesId)));

        Assert.True(data.GetProperty("canLink").GetBoolean());
        Assert.Empty(data.GetProperty("problems").EnumerateArray());
        Assert.Equal("Active", data.GetProperty("status").GetString());
        var features = data.GetProperty("features").EnumerateArray().ToDictionary(feature => feature.GetProperty("name").GetString()!);
        Assert.Equal((12, 10, 15, true, true), Feature(features["Users"]));
        Assert.Equal((3, 3, 3, true, true), Feature(features["Projects"]));
        Assert.Equal(7, features["Boards"].GetProperty("used").GetInt32());
        Assert.False(features["Boards"].GetProperty("inPlan").GetBoolean());
    }

    [Fact]
    public async Task Usage_OverThePlansMaximum_CannotBeLinked()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Crowded Ltd");
        SetUsage(suitesId, users: 16);

        var data = await DataAsync(await admin.GetAsync(UsagePath(organizationId, suitesId)));

        Assert.False(data.GetProperty("canLink").GetBoolean());
        Assert.Equal(["Users: 16 in use, but this plan allows at most 15."], Problems(data));
        Assert.False(data.GetProperty("features").EnumerateArray().Single(feature => feature.GetProperty("name").GetString() == "Users").GetProperty("fits").GetBoolean());
    }

    [Fact]
    public async Task Linking_SavesTheLink_AndSyncsSuitesRightAway()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Linked Ltd");
        SetUsage(suitesId, users: 12);

        var data = await DataAsync(await LinkAsync(admin, organizationId, suitesId));

        Assert.True(data.GetProperty("synced").GetBoolean());
        Assert.Contains(suitesId, _factory.Suites.Synced);
        var link = await ReadLinkAsync(organizationId);
        Assert.Equal(suitesId, link!.ExternalOrganizationId);
        Assert.NotNull(link.LinkedBy);
        Assert.NotNull(link.SyncedAt);
        Assert.Null(link.SyncFailedAt);
        var suites = (await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}")))
            .GetProperty("applications").EnumerateArray().Single(item => item.GetProperty("applicationId").GetGuid() == Applications.SuitesId);
        Assert.Equal(suitesId, suites.GetProperty("externalOrganizationId").GetString());
    }

    [Fact]
    public async Task Linking_OverThePlansMaximum_IsRefused_AndNothingIsSaved()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Too Big Ltd");
        SetUsage(suitesId, users: 16);

        using var response = await LinkAsync(admin, organizationId, suitesId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Users: 16 in use, but this plan allows at most 15.", await response.Content.ReadAsStringAsync());
        Assert.Null(await ReadLinkAsync(organizationId));
        Assert.DoesNotContain(suitesId, _factory.Suites.Synced);
    }

    [Fact]
    public async Task Linking_ASuitesOrganizationLinkedElsewhere_IsRefused()
    {
        var other = await SuitesUsageRenewalTests.DueOrganizationAsync(_factory);
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        SetUsage(other.ToString(), users: 2);

        using var response = await LinkAsync(admin, organizationId, other.ToString());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already linked to Suites Co", await response.Content.ReadAsStringAsync());
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task Linking_AnOrganizationAlreadyLinked_IsRefused()
    {
        var organizationId = await SuitesUsageRenewalTests.DueOrganizationAsync(_factory);
        var admin = await _factory.CreateSystemAdminClientAsync();
        var suitesId = AddSuitesOrganization("Second Ltd");
        SetUsage(suitesId, users: 2);

        using var response = await LinkAsync(admin, organizationId, suitesId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(organizationId.ToString(), (await ReadLinkAsync(organizationId))!.ExternalOrganizationId);
    }

    [Fact]
    public async Task Linking_WhenSuitesDoesNotAnswerAboutUsage_IsRefused()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Silent Ltd");

        using var response = await LinkAsync(admin, organizationId, suitesId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Company Suits did not answer", await response.Content.ReadAsStringAsync());
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task Linking_WhenTheSyncFails_KeepsTheLink_AndSaysSo()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Unsynced Ltd");
        SetUsage(suitesId, users: 2);
        _factory.Suites.SyncFails.Add(suitesId);

        var data = await DataAsync(await LinkAsync(admin, organizationId, suitesId));

        Assert.False(data.GetProperty("synced").GetBoolean());
        var link = await ReadLinkAsync(organizationId);
        Assert.Equal(suitesId, link!.ExternalOrganizationId);
        Assert.Null(link.SyncedAt);
        Assert.NotNull(link.SyncFailedAt);
    }

    [Fact]
    public async Task SyncNow_SendsTheSubscriptionAgain()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Resync Ltd");
        SetUsage(suitesId, users: 2);
        _factory.Suites.SyncFails.Add(suitesId);
        (await LinkAsync(admin, organizationId, suitesId)).EnsureSuccessStatusCode();
        _factory.Suites.SyncFails.Remove(suitesId);

        var data = await DataAsync(await admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/suites/sync", new { }));

        Assert.True(data.GetProperty("synced").GetBoolean());
        var link = await ReadLinkAsync(organizationId);
        Assert.NotNull(link!.SyncedAt);
        Assert.Contains(suitesId, _factory.Suites.Synced);
    }

    [Fact]
    public async Task SyncNow_WhenSuitesDoesNotAnswer_IsAnError_AndTheFailureIsKept()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var suitesId = AddSuitesOrganization("Still Silent Ltd");
        SetUsage(suitesId, users: 2);
        (await LinkAsync(admin, organizationId, suitesId)).EnsureSuccessStatusCode();
        _factory.Suites.SyncFails.Add(suitesId);

        using var response = await admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/suites/sync", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Company Suits did not answer", await response.Content.ReadAsStringAsync());
        var link = await ReadLinkAsync(organizationId);
        Assert.NotNull(link!.SyncFailedAt);
        Assert.True(link.SyncFailedAt > link.SyncedAt);
    }

    [Fact]
    public async Task TheOrganizationPage_ListsEveryApplication_InThePlanOrNot()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();

        var applications = (await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}")))
            .GetProperty("applications").EnumerateArray().ToDictionary(item => item.GetProperty("applicationId").GetGuid());

        Assert.True(applications[Applications.SuitesId].GetProperty("inPlan").GetBoolean());
        Assert.True(applications[Applications.SuitesId].GetProperty("canLink").GetBoolean());
        Assert.False(applications[Applications.TimeLinksId].GetProperty("inPlan").GetBoolean());
        Assert.False(applications[Applications.TimeLinksId].GetProperty("canLink").GetBoolean());
    }

    #region Private helpers

    private static string UniqueWord() => "w" + Guid.NewGuid().ToString("N")[..10];

    private static string UsagePath(Guid organizationId, string suitesId)
        => $"/api/admin/organizations/{organizationId}/suites/usage?suitesOrganizationId={suitesId}";

    private async Task<(HttpClient Admin, Guid OrganizationId)> UnlinkedOrganizationAsync()
    {
        var organizationId = await SuitesUsageRenewalTests.DueOrganizationAsync(_factory, linked: false);
        return (await _factory.CreateSystemAdminClientAsync(), organizationId);
    }

    private string AddSuitesOrganization(string name, string? id = null)
    {
        id ??= Guid.NewGuid().ToString();
        _factory.Suites.Organizations.Add(new SuitesOrganization(id, name, name.ToLowerInvariant().Replace(' ', '-'), true, DateTime.UtcNow, "Ayesha Khan", "ayesha@example.com"));
        return id;
    }

    private void SetUsage(string suitesId, int users, int projects = 3, int boards = 0)
        => _factory.Suites.Usage[suitesId] = new Dictionary<string, int> { ["users"] = users, ["projects"] = projects, ["boards"] = boards };

    private static Task<HttpResponseMessage> LinkAsync(HttpClient admin, Guid organizationId, string suitesId)
        => admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/suites/link", new { suitesOrganizationId = suitesId });

    private static (int Used, int Included, int Max, bool InPlan, bool Fits) Feature(JsonElement feature) => (
        feature.GetProperty("used").GetInt32(), feature.GetProperty("included").GetInt32(), feature.GetProperty("max").GetInt32(),
        feature.GetProperty("inPlan").GetBoolean(), feature.GetProperty("fits").GetBoolean());

    private static List<string> Problems(JsonElement data)
        => data.GetProperty("problems").EnumerateArray().Select(problem => problem.GetString()!).ToList();

    private async Task<OrganizationApplication?> ReadLinkAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OrganizationApplications.AsNoTracking()
            .SingleOrDefaultAsync(link => link.OrganizationId == organizationId && link.ApplicationId == Applications.SuitesId);
    }

    #endregion
}

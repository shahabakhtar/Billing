using System.Net;
using System.Net.Http.Json;
using Billing.Application.AppJobs;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

// The Suites plan includes 10 users (up to 5 more in one pack) and 3 projects.
[Collection(ApiCollection.Name)]
public class SuitesSetupTests
{
    private readonly BillingApiFactory _factory;

    public SuitesSetupTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Creating_WithASuitesPlan_QueuesTheSetup_ForTheAdminWhoCreatedIt()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);

        var organizationId = await CreateAsync(admin, planId, NewEmail());

        var queued = Assert.Single(_factory.Jobs.SuitesSetups, item => item.OrganizationId == organizationId);
        Assert.Equal(await AdminIdAsync(), queued.StartedByUserId);
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task Creating_WithAPlanWithoutSuites_QueuesNothing()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);

        var organizationId = await CreateAsync(admin, planId, NewEmail());

        Assert.DoesNotContain(_factory.Jobs.SuitesSetups, item => item.OrganizationId == organizationId);
    }

    [Fact]
    public async Task Creating_WhenTheOwnerIsASuitesAdmin_IsRefusedOnTheEmailField_AndSavesNothing()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);
        var email = NewEmail();
        _factory.Suites.AdminEmails.Add(email);

        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, $"Admin {UniqueWord()}", email));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single(await ErrorsAsync(response));
        Assert.Equal("Owner.Email", error.GetProperty("key").GetString());
        Assert.Equal("This email belongs to a Company Suits admin. Use another email for the owner.", error.GetProperty("message").GetString());
        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.IgnoreQueryFilters().AnyAsync(user => user.Email == email));
    }

    [Fact]
    public async Task Creating_WhenSuitesDoesNotAnswer_StillCreatesTheOrganization_AndQueuesTheSetup()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);
        var email = NewEmail();
        _factory.Suites.UnreachableEmails.Add(email);

        var organizationId = await CreateAsync(admin, planId, email);

        Assert.Contains(_factory.Jobs.SuitesSetups, item => item.OrganizationId == organizationId);
    }

    [Fact]
    public async Task SetUp_CreatesTheOrganizationInSuites_WithItsSubscription_AndSavesTheLink()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);
        var email = NewEmail();
        var name = $"Setup {UniqueWord()}";
        var organizationId = await CreateAsync(admin, planId, email, name);
        var adminId = await AdminIdAsync();

        await SetUpAsync(organizationId, adminId);

        var (request, suitesId) = Assert.Single(_factory.Suites.Created, item => item.Request.BillingOrganizationId == organizationId);
        Assert.Equal(name, request.Name);
        Assert.Equal(await SlugAsync(organizationId), request.Slug);
        Assert.Equal(CreateOrganizationTests.Country, request.CountryCode);
        Assert.Equal(("Ayesha", "Khan", email), (request.Owner.FirstName, request.Owner.LastName, request.Owner.Email));
        Assert.Equal(organizationId, request.Subscription.OrganizationId);
        var users = request.Subscription.Features.Single(feature => feature.Code == "users");
        Assert.True(users.IsEnabled);
        Assert.Equal(10, users.Limit);

        var link = await ReadLinkAsync(organizationId);
        Assert.NotNull(link);
        Assert.Equal(suitesId, link.ExternalOrganizationId);
        Assert.Equal(adminId, link.LinkedBy);
        Assert.NotNull(link.SyncedAt);
        Assert.True(link.IsActive);
    }

    [Fact]
    public async Task SetUp_WhenTheSlugIsTakenInSuites_UsesTheNextFreeNumber()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());
        var slug = await SlugAsync(organizationId);
        _factory.Suites.TakenSlugs.Add(slug);
        _factory.Suites.TakenSlugs.Add($"{slug}-2");

        await SetUpAsync(organizationId, null);

        var (request, _) = Assert.Single(_factory.Suites.Created, item => item.Request.BillingOrganizationId == organizationId);
        Assert.Equal($"{slug}-3", request.Slug);
        Assert.Equal(slug, await SlugAsync(organizationId));
    }

    [Fact]
    public async Task SetUp_RunTwice_CreatesAndLinksOnce()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());

        await SetUpAsync(organizationId, null);
        await SetUpAsync(organizationId, null);

        Assert.Single(_factory.Suites.Created, item => item.Request.BillingOrganizationId == organizationId);
        using var scope = _factory.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().OrganizationApplications
            .CountAsync(link => link.OrganizationId == organizationId && link.ApplicationId == Applications.SuitesId));
    }

    [Fact]
    public async Task SetUp_WhenSuitesDoesNotAnswer_Fails_AndSavesNoLink()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());
        _factory.Suites.Unreachable.Add(organizationId);

        await Assert.ThrowsAsync<HttpRequestException>(() => SetUpAsync(organizationId, null));

        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task SetUpAgain_QueuesTheSetup()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());

        using var response = await admin.PostAsync($"/api/admin/organizations/{organizationId}/suites/setup", null);

        response.EnsureSuccessStatusCode();
        Assert.Equal(2, _factory.Jobs.SuitesSetups.Count(item => item.OrganizationId == organizationId));
    }

    [Fact]
    public async Task SetUpAgain_WhenAlreadyLinked_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var organizationId = await SuitesUsageRenewalTests.DueOrganizationAsync(_factory);
        var queuedBefore = _factory.Jobs.SuitesSetups.Count(item => item.OrganizationId == organizationId);

        using var response = await admin.PostAsync($"/api/admin/organizations/{organizationId}/suites/setup", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Suites Co is already linked to Company Suits.", Assert.Single(await ErrorsAsync(response)).GetProperty("message").GetString());
        Assert.Equal(queuedBefore, _factory.Jobs.SuitesSetups.Count(item => item.OrganizationId == organizationId));
    }

    [Fact]
    public async Task SetUpAgain_WhenThePlanHasNoSuites_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var name = $"NoSuites {UniqueWord()}";
        var organizationId = await CreateAsync(admin, planId, NewEmail(), name);

        using var response = await admin.PostAsync($"/api/admin/organizations/{organizationId}/suites/setup", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal($"{name}'s plan does not include Company Suits.", Assert.Single(await ErrorsAsync(response)).GetProperty("message").GetString());
        Assert.DoesNotContain(_factory.Jobs.SuitesSetups, item => item.OrganizationId == organizationId);
    }

    #region Private helpers

    private static string UniqueWord() => "w" + Guid.NewGuid().ToString("N")[..10];

    private static async Task<Guid> CreateAsync(HttpClient admin, Guid planId, string ownerEmail, string? name = null)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name ?? $"Org {UniqueWord()}", ownerEmail));
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private async Task SetUpAsync(Guid organizationId, Guid? startedByUserId)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SuitesSetupService>().SetUpAsync(organizationId, startedByUserId);
    }

    private async Task<Guid> AdminIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.IgnoreQueryFilters()
            .Where(user => user.Email == TestSettings.AdminEmail).Select(user => user.Id).SingleAsync();
    }

    private async Task<string> SlugAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Organizations.IgnoreQueryFilters()
            .Where(organization => organization.Id == organizationId).Select(organization => organization.Slug).SingleAsync();
    }

    private async Task<OrganizationApplication?> ReadLinkAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OrganizationApplications.AsNoTracking()
            .SingleOrDefaultAsync(link => link.OrganizationId == organizationId && link.ApplicationId == Applications.SuitesId);
    }

    #endregion
}

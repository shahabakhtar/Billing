using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

// The plan includes 10 users and sells up to 5 more in one pack. It includes 3 projects and sells no more.
[Collection(ApiCollection.Name)]
public class ChoosePlanFitTests
{
    private readonly BillingApiFactory _factory;

    public ChoosePlanFitTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(10, 0, null)]
    [InlineData(12, 0, "Users: 12 in use, but this plan includes 10. Add at least 5 extra.")]
    [InlineData(12, 5, null)]
    [InlineData(16, 5, "Users: 16 in use, but this plan allows at most 15.")]
    public async Task CheckingAPlan_ComparesItWithTheUsageInSuites(int users, int extraUsers, string? expected)
    {
        var (admin, organizationId, planId) = await LinkedOrganizationAsync();
        SetUsers(organizationId, users);

        var errors = (await DataAsync(await PostAsync(admin, organizationId, "choose-plan/fit-check", planId, extraUsers)))
            .GetProperty("errors").EnumerateArray().Select(error => error.GetString()).ToList();

        Assert.Equal(expected == null ? [] : [expected], errors);
    }

    [Fact]
    public async Task ChoosingAPlanThatDoesNotFit_IsRefused_AndNothingChanges()
    {
        var (admin, organizationId, planId) = await LinkedOrganizationAsync();
        SetUsers(organizationId, 12);

        using var response = await PostAsync(admin, organizationId, "choose-plan", planId, extraUsers: 0);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Add at least 5 extra", await response.Content.ReadAsStringAsync());
        await AssertNothingChangedAsync(organizationId);
    }

    [Fact]
    public async Task ChoosingAPlan_WithEnoughExtras_IsAllowed()
    {
        var (admin, organizationId, planId) = await LinkedOrganizationAsync();
        SetUsers(organizationId, 12);

        using var response = await PostAsync(admin, organizationId, "choose-plan", planId, extraUsers: 5);

        Assert.Equal("PlanChange", (await DataAsync(response)).GetProperty("invoiceKind").GetString());
    }

    [Theory]
    [InlineData("choose-plan/fit-check")]
    [InlineData("choose-plan")]
    public async Task WhenSuitesDoesNotAnswer_ThePlanCannotBeChosen(string path)
    {
        var (admin, organizationId, planId) = await LinkedOrganizationAsync();

        using var response = await PostAsync(admin, organizationId, path, planId, extraUsers: 0);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.ToString();
        Assert.Contains("Company Suits did not answer", body);
        await AssertNothingChangedAsync(organizationId);
    }

    [Fact]
    public async Task AnOrganizationNotLinkedToSuites_IsNotChecked()
    {
        var (admin, organizationId, planId) = await LinkedOrganizationAsync(linked: false);

        using var response = await PostAsync(admin, organizationId, "choose-plan", planId, extraUsers: 0);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // Active on one Suits plan, with a second one to change to.
    private async Task<(HttpClient Admin, Guid OrganizationId, Guid PlanId)> LinkedOrganizationAsync(bool linked = true)
    {
        var organizationId = await SuitesUsageRenewalTests.DueOrganizationAsync(_factory, linked);
        var admin = await _factory.CreateSystemAdminClientAsync();
        return (admin, organizationId, await SuitesUsageRenewalTests.SuitesPlanAsync(_factory, admin));
    }

    private void SetUsers(Guid organizationId, int users)
        => _factory.Suites.Usage[organizationId.ToString()] = new Dictionary<string, int> { ["users"] = users, ["projects"] = 3, ["boards"] = 0 };

    private static Task<HttpResponseMessage> PostAsync(HttpClient admin, Guid organizationId, string path, Guid planId, int extraUsers)
    {
        object[] extras = extraUsers == 0 ? [] : [new { applicationFeatureId = ApplicationFeatures.SuitesUsersId, quantity = extraUsers }];
        return admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/{path}", new { planId, extras, reason = "Wants a different plan" });
    }

    private async Task AssertNothingChangedAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        var subscription = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions
            .IgnoreQueryFilters().AsNoTracking().Include(item => item.Invoices).SingleAsync(item => item.TenantId == organizationId);
        Assert.Equal((SubscriptionStatus.Active, true), (subscription.Status, subscription.IsCurrent));
        Assert.Single(subscription.Invoices);
    }
}

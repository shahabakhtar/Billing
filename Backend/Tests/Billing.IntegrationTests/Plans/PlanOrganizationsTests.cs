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
public class PlanOrganizationsTests
{
    private readonly BillingApiFactory _factory;

    public PlanOrganizationsTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task List_ShowsOrganizationsWhoseCurrentSubscriptionIsOnThePlan_NewestFirst()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);
        var tag = Guid.NewGuid().ToString("N")[..8];
        await SeedSubscriptionAsync(planId, $"Northwind {tag}", SubscriptionStatus.Active, isCurrent: true, startedDaysAgo: 5);
        await SeedSubscriptionAsync(planId, $"Indus {tag}", SubscriptionStatus.Trialing, isCurrent: true, startedDaysAgo: 1);
        await SeedSubscriptionAsync(planId, $"Former {tag}", SubscriptionStatus.Cancelled, isCurrent: false, startedDaysAgo: 40);

        using var response = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/organizations/list", new { pageNumber = 1, pageSize = 10 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal(2, data.GetProperty("totalItems").GetInt32());
        var rows = data.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([$"Indus {tag}", $"Northwind {tag}"], rows.Select(row => row.GetProperty("organizationName").GetString()));
        Assert.Equal("Trialing", rows[0].GetProperty("status").GetString());
        Assert.False(string.IsNullOrEmpty(rows[0].GetProperty("regionName").GetString()));
        Assert.False(string.IsNullOrEmpty(rows[0].GetProperty("gatewayName").GetString()));
    }

    [Fact]
    public async Task List_SearchesByOrganizationName()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);
        var tag = Guid.NewGuid().ToString("N")[..8];
        await SeedSubscriptionAsync(planId, $"Northwind {tag}", SubscriptionStatus.Active, isCurrent: true, startedDaysAgo: 2);
        await SeedSubscriptionAsync(planId, $"Indus {tag}", SubscriptionStatus.Active, isCurrent: true, startedDaysAgo: 1);

        using var response = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/organizations/list",
            new { pageNumber = 1, pageSize = 10, searchTerm = "NORTHWIND" });

        var rows = (await DataAsync(response)).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([$"Northwind {tag}"], rows.Select(row => row.GetProperty("organizationName").GetString()));
    }

    [Fact]
    public async Task List_NeedsReadPlans_AndAnExistingPlan()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);
        var outsider = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.RegionsRead);
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);

        using var forbidden = await outsider.PostAsJsonAsync($"/api/admin/plans/{planId}/organizations/list", new { });
        using var allowed = await reader.PostAsJsonAsync($"/api/admin/plans/{planId}/organizations/list", new { });
        using var missing = await admin.PostAsJsonAsync($"/api/admin/plans/{Guid.NewGuid()}/organizations/list", new { });

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private async Task<Guid> CreatePublishedPlanAsync(HttpClient admin)
    {
        var plan = await PlanPublishTests.CreateCompletePlanAsync(_factory, admin);
        (await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { })).EnsureSuccessStatusCode();
        return plan.Id;
    }

    private async Task SeedSubscriptionAsync(Guid planId, string organizationName, SubscriptionStatus status, bool isCurrent, int startedDaysAgo)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var price = await context.BillingPlanPrices.AsNoTracking().FirstAsync(entity => entity.Version.BillingPlanId == planId && entity.IsActive);
        var organizationId = Guid.NewGuid();
        context.Organizations.Add(new Organization
        {
            Id = organizationId,
            Name = organizationName,
            Slug = $"org-{organizationId:N}",
            CreatedAt = DateTime.UtcNow
        });
        context.TenantSubscriptions.Add(new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = organizationId,
            BillingPlanVersionId = price.BillingPlanVersionId,
            BillingPlanPriceId = price.Id,
            CountryCode = "PK",
            Status = status,
            CancellationReason = status == SubscriptionStatus.Cancelled ? SubscriptionCancellationReason.NotPaid : null,
            IsCurrent = isCurrent,
            StartedAt = DateTime.UtcNow.AddDays(-startedDaysAgo),
            CurrentPeriodStart = new DateOnly(2027, 1, 1),
            CurrentPeriodEnd = new DateOnly(2027, 2, 1),
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }
}

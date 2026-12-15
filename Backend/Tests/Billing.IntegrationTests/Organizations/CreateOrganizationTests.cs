using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Billing.Application.Emails;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Plans;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Organizations;

[Collection(ApiCollection.Name)]
public class CreateOrganizationTests
{
    // In no region, so it uses the default region (where the test plans are priced in PKR).
    internal const string Country = "IS";

    private readonly BillingApiFactory _factory;

    public CreateOrganizationTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Create_SavesTheOrganizationOwnerSubscriptionAndFirstInvoice_AndQueuesTheWelcomeEmail()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(admin);
        var ownerEmail = NewEmail();

        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Indus Logistics", ownerEmail,
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        var organizationId = data.GetProperty("id").GetGuid();
        Assert.Equal("Pending", data.GetProperty("subscriptionStatus").GetString());
        Assert.Equal("Open", data.GetProperty("invoiceStatus").GetString());
        Assert.Equal(6500m, data.GetProperty("invoiceTotal").GetDecimal());
        Assert.Matches(@"^INV-\d{4}-\d{6}$", data.GetProperty("invoiceNumber").GetString());

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var organization = await context.Organizations.AsNoTracking()
            .Include(item => item.Detail).ThenInclude(detail => detail!.Address)
            .Include(item => item.Settings)
            .IgnoreQueryFilters()
            .SingleAsync(item => item.Id == organizationId);
        Assert.StartsWith("indus-logistics", organization.Slug);
        Assert.NotNull(organization.TrialUsedAt);
        Assert.Equal(CompanySize.From11To50, organization.Detail!.CompanySize);
        Assert.Equal(Industry.SoftwareAndIt, organization.Detail.Industry);
        Assert.Null(organization.Detail.ReferralSource);
        Assert.Equal(Country, organization.Detail.CountryCode);
        Assert.Equal("Reykjavik", organization.Detail.Address!.City);
        Assert.Equal(Currency.PKR, organization.Settings!.DefaultCurrency);
        Assert.Equal("UTC", organization.Settings.TimeZone);

        var owner = await context.Users.AsNoTracking().SingleAsync(user => user.Id == organization.Detail.OwnerUserId);
        Assert.Equal(ownerEmail, owner.Email);
        Assert.Equal(Portal.ServicePortal, owner.Portal);
        Assert.Equal(AuthStatus.None, owner.AuthStatus);
        Assert.Null(owner.RoleId);

        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Include(item => item.PlanPrice).ThenInclude(price => price!.FeatureExtras)
            .Include(item => item.PlanApplications).ThenInclude(application => application.Features)
            .Include(item => item.FeatureAdjustments)
            .SingleAsync(item => item.TenantId == organizationId);
        Assert.True(subscription.IsCurrent);
        Assert.Equal(SubscriptionStatus.Pending, subscription.Status);
        Assert.Equal(Country, subscription.CountryCode);
        Assert.Equal(5000m, subscription.PlanPrice!.Amount);
        Assert.Single(subscription.PlanPrice.FeatureExtras);
        var timeLinks = Assert.Single(subscription.PlanApplications);
        var catalogCount = await context.ApplicationFeatures.CountAsync(feature => feature.ApplicationId == Applications.TimeLinksId);
        Assert.Equal(catalogCount, timeLinks.Features.Count);
        var adjustment = Assert.Single(subscription.FeatureAdjustments);
        Assert.Equal(FeatureAdjustmentStatus.PendingPayment, adjustment.Status);
        Assert.Equal(5, adjustment.Quantity);

        var invoice = await context.BillingInvoices.IgnoreQueryFilters().AsNoTracking().Include(item => item.Lines)
            .SingleAsync(item => item.TenantSubscriptionId == subscription.Id);
        Assert.Equal(InvoiceKind.First, invoice.Kind);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7), invoice.DueOn);
        Assert.Equal(ownerEmail, invoice.PayerEmail);
        Assert.Equal(2, invoice.Lines.Count);
        Assert.Equal(1500m, invoice.Lines.Single(line => line.LineType == InvoiceLineType.ExtraUnits).LineTotal);

        var email = await context.EmailOutboxMessages.AsNoTracking().SingleAsync(message => message.ToEmail == ownerEmail);
        Assert.Equal(invoice.Id, email.AttachedInvoiceId);
        Assert.Contains("Welcome to", email.Subject);
        Assert.Contains(invoice.Number, email.HtmlBody);

        var pdf = await scope.ServiceProvider.GetRequiredService<IInvoicePdfRenderer>().RenderAsync(invoice.Id);
        Assert.Equal($"{invoice.Number}.pdf", pdf!.FileName);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf.Content, 0, 4));
    }

    [Fact]
    public async Task Create_WithATrialPlan_IsTrialing_AndTheInvoiceIsDueWhenTheTrialEnds()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(admin, trialDays: 14);

        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Trial Co", NewEmail()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal("Trialing", data.GetProperty("subscriptionStatus").GetString());
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14), DateOnly.Parse(data.GetProperty("dueOn").GetString()!));
    }

    [Fact]
    public async Task Create_OnTheUnrestrictedPlan_IsPaidAndActive_AndOnlyOwnersMayChooseIt()
    {
        var owner = await _factory.CreateSystemAdminClientAsync();
        await PlanPublishTests.DefaultRegionIdAsync(_factory, owner);
        var unrestrictedId = await UnrestrictedPlanIdAsync();
        var creator = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.OrganizationsCreate);

        using var refused = await creator.PostAsJsonAsync("/api/admin/organizations", Request(unrestrictedId, "Internal Team", NewEmail()));
        using var created = await owner.PostAsJsonAsync("/api/admin/organizations", Request(unrestrictedId, "Internal Team", NewEmail()));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("PlanId", (await ErrorsAsync(refused))[0].GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var data = await DataAsync(created);
        Assert.Equal("Active", data.GetProperty("subscriptionStatus").GetString());
        Assert.Equal("Paid", data.GetProperty("invoiceStatus").GetString());
        Assert.Equal(0m, data.GetProperty("invoiceTotal").GetDecimal());
    }

    [Fact]
    public async Task PlanOptions_ListPlansOnSaleInTheRegion_WithUnrestrictedOnlyForOwners()
    {
        var owner = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(owner);
        var unrestrictedId = await UnrestrictedPlanIdAsync();
        var creator = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.OrganizationsCreate);

        var planName = await PlanNameAsync(planId);

        Assert.Contains(planId, await PlanOptionIdsAsync(owner, planName));
        Assert.Contains(unrestrictedId, await PlanOptionIdsAsync(owner, "Unrestricted"));
        Assert.Contains(planId, await PlanOptionIdsAsync(creator, planName));
        Assert.DoesNotContain(unrestrictedId, await PlanOptionIdsAsync(creator, "Unrestricted"));
    }

    [Fact]
    public async Task PlanOptions_ArePaged_AndFilteredByIntervalTrialAndSearch()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(admin);
        var planName = await PlanNameAsync(planId);

        var found = await PlanOptionsAsync(admin, planName);
        var monthly = await PlanOptionsAsync(admin, planName, new { interval = new[] { "Monthly" }, hasTrial = false });
        var yearly = await PlanOptionsAsync(admin, planName, new { interval = new[] { "Yearly" } });
        var withTrial = await PlanOptionsAsync(admin, planName, new { hasTrial = true });
        var onePerPage = await PlanOptionsAsync(admin, null, pageSize: 1);

        var option = Assert.Single(found.GetProperty("items").EnumerateArray());
        Assert.Equal(planId, option.GetProperty("id").GetGuid());
        Assert.Equal(await RegionCashPriceIdAsync(planId), option.GetProperty("priceId").GetGuid());
        Assert.Equal(1, found.GetProperty("totalItems").GetInt32());
        Assert.False(string.IsNullOrEmpty(found.GetProperty("region").GetProperty("name").GetString()));
        Assert.Single(monthly.GetProperty("items").EnumerateArray());
        Assert.Empty(yearly.GetProperty("items").EnumerateArray());
        Assert.Empty(withTrial.GetProperty("items").EnumerateArray());
        Assert.Single(onePerPage.GetProperty("items").EnumerateArray());
        Assert.True(onePerPage.GetProperty("totalItems").GetInt32() >= 2);
    }

    [Fact]
    public async Task Create_ReusesAnExistingOrganizationUser_AndNumbersTheSlugAndInvoices()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(admin);
        var ownerEmail = NewEmail();
        var name = $"Twin {Guid.NewGuid():N}"[..14];

        var first = await DataAsync(await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name, ownerEmail)));
        var second = await DataAsync(await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name, ownerEmail.ToUpperInvariant())));

        Assert.Equal(first.GetProperty("ownerUserId").GetGuid(), second.GetProperty("ownerUserId").GetGuid());
        Assert.Equal(first.GetProperty("slug").GetString() + "-2", second.GetProperty("slug").GetString());
        Assert.Equal(Sequence(first) + 1, Sequence(second));
    }

    [Fact]
    public async Task Create_RefusesAnAdminsEmailForTheOwner()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(admin);

        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Admin Owned", TestSettings.AdminEmail));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Owner.Email", (await ErrorsAsync(response))[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task Create_RefusesExtrasOutsideThePlansLimits()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(admin);

        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Too Many", NewEmail(),
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 15 }]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Extras", (await ErrorsAsync(response))[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task Create_ChecksTheRequiredFields()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", new { owner = new { } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var keys = (await ErrorsAsync(response)).Select(error => error.GetProperty("key").GetString()).ToList();
        Assert.Contains("Name", keys);
        Assert.Contains("CountryCode", keys);
        Assert.Contains("CompanySize", keys);
        Assert.Contains("Industry", keys);
        Assert.Contains("Owner.FirstName", keys);
        Assert.Contains("Owner.LastName", keys);
        Assert.Contains("Owner.Email", keys);
        Assert.Contains("PlanId", keys);
    }

    [Fact]
    public async Task Endpoints_NeedCreateOrganizations()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(admin);
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.OrganizationsRead, Permissions.PlansRead);

        using var options = await reader.PostAsJsonAsync($"/api/admin/organizations/plan-options/list?countryCode={Country}", new { });
        using var create = await reader.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Nope", NewEmail()));

        Assert.Equal(HttpStatusCode.Forbidden, options.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    internal static object Request(Guid planId, string name, string ownerEmail, object[]? extras = null) => new
    {
        name,
        countryCode = Country,
        companySize = "From11To50",
        industry = "SoftwareAndIt",
        address = new { line1 = "1 Harbour Road", city = "Reykjavik" },
        owner = new { firstName = "Ayesha", lastName = "Khan", email = ownerEmail },
        planId,
        extras = extras ?? []
    };

    private Task<Guid> PublishedPlanAsync(HttpClient admin, int trialDays = 0) => PublishedPlanAsync(_factory, admin, trialDays);

    internal static async Task<Guid> PublishedPlanAsync(BillingApiFactory factory, HttpClient admin, int trialDays = 0)
    {
        var plan = await PlanPublishTests.CreateCompletePlanAsync(factory, admin);
        (await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { })).EnsureSuccessStatusCode();
        if (trialDays > 0)
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanVersions
                .Where(version => version.BillingPlanId == plan.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.TrialDays, trialDays));
        }
        return plan.Id;
    }

    private async Task<Guid> UnrestrictedPlanIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Regions created by other tests get the plan's free price on the next seed, as at startup.
        Billing.WebApi.Seeders.UnrestrictedPlanSeeder.Seed(context);
        return await context.BillingPlans.Where(plan => plan.IsUnrestricted).Select(plan => plan.Id).SingleAsync();
    }

    private static async Task<List<Guid>> PlanOptionIdsAsync(HttpClient client, string search)
        => (await PlanOptionsAsync(client, search)).GetProperty("items").EnumerateArray().Select(plan => plan.GetProperty("id").GetGuid()).ToList();

    private static async Task<JsonElement> PlanOptionsAsync(HttpClient client, string? search, object? filters = null, int pageSize = 10)
    {
        using var response = await client.PostAsJsonAsync($"/api/admin/organizations/plan-options/list?countryCode={Country}",
            new { pageNumber = 1, pageSize, searchTerm = search, filters });
        response.EnsureSuccessStatusCode();
        return await DataAsync(response);
    }

    private async Task<string> PlanNameAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlans
            .Where(plan => plan.Id == planId).Select(plan => plan.Name).SingleAsync();
    }

    private async Task<Guid> RegionCashPriceIdAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanPrices
            .Where(price => price.Version.BillingPlanId == planId && price.Gateway.IsCash && price.IsActive && price.Region.IsDefault)
            .Select(price => price.Id).SingleAsync();
    }

    private static int Sequence(JsonElement created) => int.Parse(created.GetProperty("invoiceNumber").GetString()![^6..]);

    internal static string NewEmail() => $"owner.{Guid.NewGuid():N}@tests.local";

    internal static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }

    internal static async Task<List<JsonElement>> ErrorsAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors").EnumerateArray().Select(error => error.Clone()).ToList();
    }
}

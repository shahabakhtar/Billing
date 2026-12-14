using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Regions;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

[Collection(ApiCollection.Name)]
public class OrganizationReadTests
{
    private readonly BillingApiFactory _factory;

    public OrganizationReadTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task List_FindsAnOrganizationByItsOwnersEmail_WithItsCurrentPlan()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        var created = await CreateAsync(admin, planId, "Listed Co", ownerEmail);

        var items = await ListAsync(admin, new { searchTerm = ownerEmail });

        var item = Assert.Single(items);
        Assert.Equal(created, item.GetProperty("id").GetGuid());
        Assert.Equal("Ayesha Khan", item.GetProperty("ownerName").GetString());
        Assert.Equal(CreateOrganizationTests.Country, item.GetProperty("countryCode").GetString());
        var subscription = item.GetProperty("subscription");
        Assert.Equal(planId, subscription.GetProperty("planId").GetGuid());
        Assert.Equal("Pending", subscription.GetProperty("status").GetString());
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.Parse(subscription.GetProperty("nextDate").GetString()!));
    }

    [Fact]
    public async Task List_FiltersByTheSubscriptionsStatus()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plain = await PublishedPlanAsync(_factory, admin);
        var withTrial = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var prefix = $"Filter {Guid.NewGuid():N}"[..15];
        await CreateAsync(admin, plain, prefix + " Pending", NewEmail());
        var trialing = await CreateAsync(admin, withTrial, prefix + " Trial", NewEmail());

        var items = await ListAsync(admin, new { searchTerm = prefix, filters = new { status = new[] { "Trialing" } } });

        Assert.Equal(trialing, Assert.Single(items).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Get_ShowsTheDetailsOwnerAndTheSubscriptionsCopyWithExtrasWaitingForPayment()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        var id = await CreateAsync(admin, planId, "Page Co", ownerEmail,
            [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);

        var page = await GetAsync(admin, $"/api/admin/organizations/{id}");

        Assert.Equal("From11To50", page.GetProperty("companySize").GetString());
        Assert.Equal("PKR", page.GetProperty("currency").GetString());
        Assert.Contains("Reykjavik", page.GetProperty("address").GetString());
        var owner = Assert.Single(page.GetProperty("users").EnumerateArray());
        Assert.True(owner.GetProperty("isOwner").GetBoolean());
        Assert.Equal(ownerEmail, owner.GetProperty("email").GetString());
        Assert.Equal(1, page.GetProperty("invoiceCount").GetInt32());
        var nextInvoice = page.GetProperty("nextInvoice");
        Assert.Equal(6500m, nextInvoice.GetProperty("total").GetDecimal());

        var subscription = page.GetProperty("subscription");
        Assert.Equal("Pending", subscription.GetProperty("status").GetString());
        Assert.Equal(5000m, subscription.GetProperty("amount").GetDecimal());
        var timeLinks = Assert.Single(subscription.GetProperty("applications").EnumerateArray());
        var users = timeLinks.GetProperty("features").EnumerateArray()
            .Single(feature => feature.GetProperty("applicationFeatureId").GetGuid() == ApplicationFeatures.TimeLinksUsersId);
        Assert.Equal(5, users.GetProperty("pendingExtra").GetInt32());
        Assert.Equal(0, users.GetProperty("activeExtra").GetInt32());
        Assert.Equal(nextInvoice.GetProperty("number").GetString(), users.GetProperty("pendingInvoiceNumber").GetString());
        Assert.True(Assert.Single(page.GetProperty("applications").EnumerateArray()).GetProperty("inPlan").GetBoolean());
    }

    [Fact]
    public async Task Invoices_ListTheOrganizationsInvoices_AndShowOneAsIssued()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        var id = await CreateAsync(admin, planId, "Invoice Co", ownerEmail,
            [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);

        var list = (await GetAsync(admin, $"/api/admin/organizations/{id}/invoices")).EnumerateArray().ToList();
        var row = Assert.Single(list);
        var invoiceId = row.GetProperty("id").GetGuid();
        var invoice = await GetAsync(admin, $"/api/admin/organizations/{id}/invoices/{invoiceId}");

        Assert.Equal("First", row.GetProperty("kind").GetString());
        Assert.Equal("Open", invoice.GetProperty("status").GetString());
        Assert.Equal(6500m, invoice.GetProperty("amountDue").GetDecimal());
        Assert.Equal(ownerEmail, invoice.GetProperty("payerEmail").GetString());
        Assert.Equal("Cash", invoice.GetProperty("gatewayName").GetString());
        var lines = invoice.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(["Plan", "ExtraUnits"], lines.Select(line => line.GetProperty("lineType").GetString()));
        Assert.True(DateOnly.Parse(invoice.GetProperty("payableUntil").GetString()!) > DateOnly.Parse(invoice.GetProperty("dueOn").GetString()!));
    }

    [Fact]
    public async Task Invoice_OfAnotherOrganization_IsNotFound()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var first = await CreateAsync(admin, planId, "First Co", NewEmail());
        var second = await CreateAsync(admin, planId, "Second Co", NewEmail());
        var invoiceId = (await GetAsync(admin, $"/api/admin/organizations/{first}/invoices"))[0].GetProperty("id").GetGuid();

        using var response = await admin.GetAsync($"/api/admin/organizations/{second}/invoices/{invoiceId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OwnerEmail_SaysWhetherItIsFree_AnOrganizationUser_OrAnAdmin()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        await CreateAsync(admin, planId, "Owned Co", ownerEmail);

        var free = await GetAsync(admin, $"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(NewEmail())}");
        var user = await GetAsync(admin, $"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(ownerEmail.ToUpperInvariant())}");
        var adminEmail = await GetAsync(admin, $"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(TestSettings.AdminEmail)}");

        Assert.Equal("Free", free.GetProperty("status").GetString());
        Assert.Equal("OrganizationUser", user.GetProperty("status").GetString());
        Assert.Equal("Ayesha", user.GetProperty("firstName").GetString());
        Assert.Equal(1, user.GetProperty("ownedOrganizations").GetInt32());
        Assert.Equal("Admin", adminEmail.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Endpoints_NeedTheirPermissions()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var id = await CreateAsync(admin, planId, "Guarded Co", NewEmail());
        var planReader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.OrganizationsRead);

        using var list = await planReader.PostAsJsonAsync("/api/admin/organizations/list", new { });
        using var page = await planReader.GetAsync($"/api/admin/organizations/{id}");
        using var invoices = await planReader.GetAsync($"/api/admin/organizations/{id}/invoices");
        using var readerPage = await reader.GetAsync($"/api/admin/organizations/{id}");
        using var readerOwnerCheck = await reader.GetAsync($"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(NewEmail())}");

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, invoices.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readerPage.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerOwnerCheck.StatusCode);
    }

    private static async Task<Guid> CreateAsync(HttpClient admin, Guid planId, string name, string ownerEmail, object[]? extras = null)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name, ownerEmail, extras));
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient admin, object request)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations/list", request);
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("items").EnumerateArray().ToList();
    }

    private static async Task<JsonElement> GetAsync(HttpClient admin, string url)
    {
        using var response = await admin.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await DataAsync(response);
    }
}

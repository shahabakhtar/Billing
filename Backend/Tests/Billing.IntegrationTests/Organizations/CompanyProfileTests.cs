using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

[Collection(ApiCollection.Name)]
public class CompanyProfileTests
{
    private readonly BillingApiFactory _factory;

    public CompanyProfileTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Save_StoresTheProfile_AndNewInvoicesCopyItAsTheSeller()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Seller {Guid.NewGuid():N}"[..14];

        var saved = await SaveAsync(admin, Profile(name, await RowVersionAsync(admin)));
        var planId = await PublishedPlanAsync(_factory, admin);
        using var created = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Buyer Co", NewEmail()));
        created.EnsureSuccessStatusCode();
        var invoiceId = (await DataAsync(created)).GetProperty("invoiceId").GetGuid();

        Assert.True(saved.GetProperty("isFilledIn").GetBoolean());
        Assert.Equal("billing@seller.test", saved.GetProperty("email").GetString());
        Assert.Equal("Lahore", saved.GetProperty("address").GetProperty("city").GetString());
        Assert.Equal("Pakistan", saved.GetProperty("address").GetProperty("countryName").GetString());
        using var scope = _factory.Services.CreateScope();
        var invoice = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices
            .IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == invoiceId);
        Assert.Equal(name, invoice.SellerName);
        Assert.Equal("billing@seller.test", invoice.SellerEmail);
        Assert.Contains("Lahore", invoice.SellerAddress);
    }

    [Fact]
    public async Task Save_WithAStaleRowVersion_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var first = await SaveAsync(admin, Profile("First Seller", await RowVersionAsync(admin)));
        var stale = first.GetProperty("rowVersion").GetUInt32();
        await SaveAsync(admin, Profile("Second Seller", stale));

        using var response = await admin.PutAsJsonAsync("/api/admin/company-profile", Profile("Third Seller", stale));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("RowVersion", (await ErrorsAsync(response))[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task Save_ChecksTheRequiredFields_AndAnAddressNeedsItsFirstLineAndCity()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync("/api/admin/company-profile", new { address = new { postalCode = "54000" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var keys = (await ErrorsAsync(response)).Select(error => error.GetProperty("key").GetString()).ToList();
        Assert.Contains("Name", keys);
        Assert.Contains("Email", keys);
        Assert.Contains("Address.Line1", keys);
        Assert.Contains("Address.City", keys);
    }

    [Fact]
    public async Task Endpoints_NeedTheCompanyProfilePermissions()
    {
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.CompanyProfileRead);
        var other = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);

        using var read = await reader.GetAsync("/api/admin/company-profile");
        using var save = await reader.PutAsJsonAsync("/api/admin/company-profile", Profile("Nope", null));
        using var otherRead = await other.GetAsync("/api/admin/company-profile");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, save.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherRead.StatusCode);
    }

    private static object Profile(string name, uint? rowVersion) => new
    {
        name,
        email = "billing@seller.test",
        phoneNumber = "+92 42 3500 0000",
        address = new { line1 = "12 Main Boulevard", city = "Lahore", state = "Punjab", postalCode = "54000" },
        countryCode = "PK",
        rowVersion
    };

    private static async Task<uint?> RowVersionAsync(HttpClient admin)
    {
        using var response = await admin.GetAsync("/api/admin/company-profile");
        response.EnsureSuccessStatusCode();
        var data = await DataAsync(response);
        return data.TryGetProperty("rowVersion", out var version) && version.ValueKind == JsonValueKind.Number ? version.GetUInt32() : null;
    }

    private static async Task<JsonElement> SaveAsync(HttpClient admin, object profile)
    {
        using var response = await admin.PutAsJsonAsync("/api/admin/company-profile", profile);
        response.EnsureSuccessStatusCode();
        return await DataAsync(response);
    }
}

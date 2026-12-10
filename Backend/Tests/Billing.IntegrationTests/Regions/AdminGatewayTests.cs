using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Regions;

[Collection(ApiCollection.Name)]
public class AdminGatewayTests
{
    private readonly BillingApiFactory _factory;

    public AdminGatewayTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TheList_IsPaged_WithCashFirst_ThenByName()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var firstPage = await admin.PostAsJsonAsync("/api/admin/gateways/list", new { pageNumber = 1, pageSize = 2 });
        using var everything = await admin.PostAsJsonAsync("/api/admin/gateways/list", new { pageSize = 100 });

        var page = await DataAsync(firstPage);
        Assert.Equal(2, page.GetProperty("items").GetArrayLength());
        var all = (await DataAsync(everything)).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(page.GetProperty("totalItems").GetInt32(), all.Count);
        Assert.True(all[0].GetProperty("isCash").GetBoolean());
        var online = all.Skip(1).Select(gateway => gateway.GetProperty("name").GetString()!).ToList();
        Assert.Equal(online.Order(StringComparer.Ordinal), online);
        Assert.False(all[0].TryGetProperty("regions", out _));
    }

    [Theory]
    [InlineData("strip")]
    [InlineData("STRIPE")]
    public async Task Search_MatchesTheNameOrCode(string term)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/gateways/list", new { searchTerm = term });

        var gateway = Assert.Single((await DataAsync(response)).GetProperty("items").EnumerateArray());
        Assert.Equal(BillingGateways.Stripe, gateway.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Details_ListTheRegionsTheGatewayIsAttachedTo()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Gw {Guid.NewGuid():N}"[..13];
        using var created = await admin.PostAsJsonAsync("/api/admin/regions", new { name, currency = "USD", isActive = true, isDefault = false });
        var regionId = (await DataAsync(created)).GetProperty("id").GetGuid();
        var cashId = await GatewayIdAsync(BillingGateways.Cash);

        using var response = await admin.GetAsync($"/api/admin/gateways/{cashId}");

        var details = await DataAsync(response);
        Assert.True(details.GetProperty("isCash").GetBoolean());
        var region = Assert.Single(details.GetProperty("regions").EnumerateArray(), region => region.GetProperty("regionId").GetGuid() == regionId);
        Assert.Equal(name, region.GetProperty("name").GetString());
        Assert.True(region.GetProperty("isEnabled").GetBoolean());
    }

    [Fact]
    public async Task AMissingGateway_IsNotFound()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.GetAsync($"/api/admin/gateways/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TheListAndDetails_NeedReadGateways()
    {
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.GatewaysRead);
        var regionReader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.RegionsRead);
        var cashId = await GatewayIdAsync(BillingGateways.Cash);

        using var list = await reader.PostAsJsonAsync("/api/admin/gateways/list", new { });
        using var details = await reader.GetAsync($"/api/admin/gateways/{cashId}");
        using var picker = await reader.GetAsync("/api/admin/gateways");
        using var otherList = await regionReader.PostAsJsonAsync("/api/admin/gateways/list", new { });
        using var otherDetails = await regionReader.GetAsync($"/api/admin/gateways/{cashId}");

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Equal(HttpStatusCode.OK, picker.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherList.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherDetails.StatusCode);
    }

    private async Task<Guid> GatewayIdAsync(string code)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingGateways
            .Where(gateway => gateway.Code == code).Select(gateway => gateway.Id).SingleAsync();
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }
}

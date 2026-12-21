using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Invoices;

// Both invoice lists say how each invoice is paid (Cash or Polar), and can show only one of them.
[Collection(ApiCollection.Name)]
public class InvoiceGatewayListTests
{
    private readonly BillingApiFactory _factory;

    public InvoiceGatewayListTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TheInvoicesList_ShowsHowEachInvoiceIsPaid_AndFiltersByIt()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Gateway Co {Guid.NewGuid():N}";
        var cash = await CreateAsync(admin, name);
        var polar = await CreateAsync(admin, name);
        await PayOnlineAsync(polar);

        var all = await ListAsync(admin, "/api/admin/invoices/list", new { searchTerm = name });
        var onlyPolar = await ListAsync(admin, "/api/admin/invoices/list", new { searchTerm = name, filters = new { gateway = new[] { BillingGateways.Polar } } });

        Assert.Equal(("cash", "Cash"), Gateway(all.Single(item => item.GetProperty("id").GetGuid() == cash.InvoiceId)));
        Assert.Equal(("polar", "Polar"), Gateway(all.Single(item => item.GetProperty("id").GetGuid() == polar.InvoiceId)));
        Assert.Equal([polar.InvoiceId], onlyPolar.Select(item => item.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task AnOrganizationsInvoices_ShowHowEachIsPaid_AndFilterByIt()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, "Gateway Org Co");
        var url = $"/api/admin/organizations/{created.OrganizationId}/invoices/list";

        var all = await ListAsync(admin, url, new { });
        var onlyPolar = await ListAsync(admin, url, new { filters = new { gateway = new[] { BillingGateways.Polar } } });
        var onlyCash = await ListAsync(admin, url, new { filters = new { gateway = new[] { BillingGateways.Cash } } });

        Assert.Equal(("cash", "Cash"), Gateway(Assert.Single(all)));
        Assert.Empty(onlyPolar);
        Assert.Single(onlyCash);
    }

    #region Private helpers

    private sealed record Created(Guid OrganizationId, Guid InvoiceId);

    private async Task<Created> CreateAsync(HttpClient admin, string name)
    {
        var planId = await PublishedPlanAsync(_factory, admin);
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name, NewEmail(), []));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();
        using var scope = _factory.Services.CreateScope();
        var invoiceId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
            .Where(invoice => invoice.TenantId == organizationId).Select(invoice => invoice.Id).SingleAsync();
        return new Created(organizationId, invoiceId);
    }

    // The test plan sells at the Cash price only, so the invoice is moved to Polar as if it was issued online.
    private async Task PayOnlineAsync(Created created)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var polarId = await context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Polar).Select(gateway => gateway.Id).SingleAsync();
        await context.BillingInvoices.IgnoreQueryFilters().Where(invoice => invoice.Id == created.InvoiceId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(invoice => invoice.BillingGatewayId, polarId));
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient admin, string url, object request)
    {
        using var response = await admin.PostAsJsonAsync(url, request);
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("items").EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static (string?, string?) Gateway(JsonElement item)
        => (item.TryGetProperty("gatewayCode", out var code) ? code.GetString() : null,
            item.TryGetProperty("gatewayName", out var name) ? name.GetString() : null);

    #endregion
}

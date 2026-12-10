using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Invoices.InvoiceStructureTests;

namespace Billing.IntegrationTests.Regions;

[Collection(ApiCollection.Name)]
public class RegionGatewayTests
{
    private readonly BillingApiFactory _factory;

    public RegionGatewayTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Gateways_AreListedReadOnly_WithStripeNotAMerchantOfRecord()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.GetAsync("/api/admin/gateways");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var gateways = (await DataAsync(response)).EnumerateArray().ToDictionary(gateway => gateway.GetProperty("code").GetString()!);
        Assert.True(gateways[BillingGateways.Cash].GetProperty("isCash").GetBoolean());
        Assert.True(gateways[BillingGateways.Polar].GetProperty("isMerchantOfRecord").GetBoolean());
        Assert.False(gateways[BillingGateways.Stripe].GetProperty("isMerchantOfRecord").GetBoolean());
    }

    [Fact]
    public async Task ANewRegion_HasCashAttachedAndEnabled_AndNoOnlineGateway()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Test {Marker()}";

        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(name));
        var gateway = Assert.Single((await DataAsync(response)).GetProperty("gateways").EnumerateArray());
        using var list = await admin.PostAsJsonAsync("/api/admin/regions/list", new { searchTerm = name });

        Assert.Equal(BillingGateways.Cash, gateway.GetProperty("code").GetString());
        Assert.True(gateway.GetProperty("isEnabled").GetBoolean());
        var row = Assert.Single((await DataAsync(list)).GetProperty("items").EnumerateArray());
        Assert.False(row.GetProperty("hasOnlineGateway").GetBoolean());
        Assert.False(row.GetProperty("hasActiveOnlineGateway").GetBoolean());
    }

    [Fact]
    public async Task Gateways_AreAttachedOneByOne_InCheckoutOrder_AndTheListShowsTheOnlineWarnings()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var name = $"Test {Marker()}";
        var region = await CreateAsync(admin, name);

        using var stripe = await AttachAsync(admin, region, ids[BillingGateways.Stripe], isEnabled: false);
        using var polar = await AttachAsync(admin, region, ids[BillingGateways.Polar], isEnabled: false);
        using var list = await admin.PostAsJsonAsync("/api/admin/regions/list", new { searchTerm = name });

        Assert.Equal(HttpStatusCode.OK, stripe.StatusCode);
        Assert.Equal([BillingGateways.Cash, BillingGateways.Stripe, BillingGateways.Polar], await CodesAsync(polar));
        var row = Assert.Single((await DataAsync(list)).GetProperty("items").EnumerateArray());
        Assert.True(row.GetProperty("hasOnlineGateway").GetBoolean());
        Assert.False(row.GetProperty("hasActiveOnlineGateway").GetBoolean());
    }

    [Fact]
    public async Task AGateway_IsEnabledDisabledAndDetachedOneByOne()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var region = await CreateAsync(admin);
        (await AttachAsync(admin, region, ids[BillingGateways.Stripe], isEnabled: false)).Dispose();

        using var enable = await SetEnabledAsync(admin, region, ids[BillingGateways.Stripe], true);
        var enabled = (await DataAsync(enable)).GetProperty("gateways").EnumerateArray()
            .Single(gateway => gateway.GetProperty("code").GetString() == BillingGateways.Stripe);
        using var detach = await DetachAsync(admin, region, ids[BillingGateways.Stripe]);
        using var again = await DetachAsync(admin, region, ids[BillingGateways.Stripe]);

        Assert.True(enabled.GetProperty("isEnabled").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, detach.StatusCode);
        Assert.Equal([BillingGateways.Cash], await CodesAsync(detach));
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task Gateways_AreReordered_WhenEveryAttachedGatewayIsListedOnce()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var region = await CreateAsync(admin);
        (await AttachAsync(admin, region, ids[BillingGateways.Stripe])).Dispose();

        using var incomplete = await ReorderAsync(admin, region, ids[BillingGateways.Stripe]);
        using var reordered = await ReorderAsync(admin, region, ids[BillingGateways.Stripe], ids[BillingGateways.Cash]);

        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        Assert.Equal("GatewayIds", (await FirstErrorAsync(incomplete)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.OK, reordered.StatusCode);
        Assert.Equal([BillingGateways.Stripe, BillingGateways.Cash], await CodesAsync(reordered));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cash_CannotBeDetachedOrDisabled(bool detach)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var region = await CreateAsync(admin);

        using var response = detach
            ? await DetachAsync(admin, region, ids[BillingGateways.Cash])
            : await SetEnabledAsync(admin, region, ids[BillingGateways.Cash], false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Cash is always available in every region. It can't be detached or disabled.",
            (await FirstErrorAsync(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task AGatewayUsedByAPlanPrice_CanBeDisabled_ButNotDetached()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var (regionId, _) = await SeedPricedRegionAsync(ids[BillingGateways.Stripe]);
        (await AttachAsync(admin, regionId, ids[BillingGateways.Stripe])).Dispose();

        using var disable = await SetEnabledAsync(admin, regionId, ids[BillingGateways.Stripe], false);
        using var detach = await DetachAsync(admin, regionId, ids[BillingGateways.Stripe]);

        Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
        var stripe = (await DataAsync(disable)).GetProperty("gateways").EnumerateArray()
            .Single(gateway => gateway.GetProperty("code").GetString() == BillingGateways.Stripe);
        Assert.False(stripe.GetProperty("isEnabled").GetBoolean());
        Assert.Equal(1, stripe.GetProperty("priceCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, detach.StatusCode);
        var regionName = (await DataAsync(disable)).GetProperty("name").GetString();
        Assert.Equal($"Stripe is used by 1 plan price in {regionName}. It can't be detached; you can only disable it.",
            (await FirstErrorAsync(detach)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task AGatewaySwitchedOffInCode_CannotBeNewlyAttached()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var region = await CreateAsync(admin);
        var retired = await AddInactiveGatewayAsync();

        using var response = await AttachAsync(admin, region, retired);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Retired Pay is switched off and can't be attached.", (await FirstErrorAsync(response)).GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnAlreadyAttachedOrUnknownGateway_IsRefused(bool alreadyAttached)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var region = await CreateAsync(admin);

        using var response = await AttachAsync(admin, region, alreadyAttached ? ids[BillingGateways.Cash] : Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("GatewayId", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task TheDisableCheck_CountsWhatTheGatewayAffects()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var (regionId, subscription) = await SeedPricedRegionAsync(ids[BillingGateways.Stripe]);
        (await AttachAsync(admin, regionId, ids[BillingGateways.Stripe])).Dispose();
        await SeedRenewalWithPendingPaymentAsync(subscription, regionId, ids[BillingGateways.Stripe]);

        using var lastOnline = await admin.GetAsync($"/api/admin/regions/{regionId}/gateways/{ids[BillingGateways.Stripe]}/impact");
        (await AttachAsync(admin, regionId, ids[BillingGateways.Polar])).Dispose();
        using var withPolar = await admin.GetAsync($"/api/admin/regions/{regionId}/gateways/{ids[BillingGateways.Stripe]}/impact");

        var impact = await DataAsync(lastOnline);
        Assert.Equal("Stripe", impact.GetProperty("gatewayName").GetString());
        Assert.Equal(1, impact.GetProperty("paymentsInProgress").GetInt32());
        Assert.Equal(1, impact.GetProperty("unpaidInvoices").GetInt32());
        Assert.Equal(1, impact.GetProperty("renewalsDueSoon").GetInt32());
        Assert.Equal(14, impact.GetProperty("renewalsWindowDays").GetInt32());
        Assert.Equal(1, impact.GetProperty("priceCount").GetInt32());
        Assert.True(impact.GetProperty("isLastOnlineGateway").GetBoolean());
        Assert.False((await DataAsync(withPolar)).GetProperty("isLastOnlineGateway").GetBoolean());
    }

    [Fact]
    public async Task TheDisableCheck_ForAGatewayNotInTheRegion_IsNotFound()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var ids = await GatewayIdsAsync();
        var region = await CreateAsync(admin);

        using var response = await admin.GetAsync($"/api/admin/regions/{region}/gateways/{ids[BillingGateways.Stripe]}/impact");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static object Save(string name) => new { name, currency = "PKR", isActive = true, isDefault = false };

    private static async Task<Guid> CreateAsync(HttpClient admin, string? name = null)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/regions", Save(name ?? $"Test {Marker()}"));
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> AttachAsync(HttpClient admin, Guid regionId, Guid gatewayId, bool isEnabled = true)
        => admin.PostAsJsonAsync($"/api/admin/regions/{regionId}/gateways", new { gatewayId, isEnabled });

    private static Task<HttpResponseMessage> DetachAsync(HttpClient admin, Guid regionId, Guid gatewayId)
        => admin.DeleteAsync($"/api/admin/regions/{regionId}/gateways/{gatewayId}");

    private static Task<HttpResponseMessage> SetEnabledAsync(HttpClient admin, Guid regionId, Guid gatewayId, bool isEnabled)
        => admin.PutAsJsonAsync($"/api/admin/regions/{regionId}/gateways/{gatewayId}", new { isEnabled });

    private static Task<HttpResponseMessage> ReorderAsync(HttpClient admin, Guid regionId, params Guid[] gatewayIds)
        => admin.PutAsJsonAsync($"/api/admin/regions/{regionId}/gateways/order", new { gatewayIds });

    private static async Task<string?[]> CodesAsync(HttpResponseMessage response)
        => (await DataAsync(response)).GetProperty("gateways").EnumerateArray()
            .Select(gateway => gateway.GetProperty("code").GetString()).ToArray();

    private async Task<Dictionary<string, Guid>> GatewayIdsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingGateways
            .ToDictionaryAsync(gateway => gateway.Code, gateway => gateway.Id);
    }

    // A plan price in a fresh region that lists the gateway, and a subscription on it.
    private async Task<(Guid RegionId, TenantSubscription Subscription)> SeedPricedRegionAsync(Guid gatewayId)
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var regionId = await context.BillingPlanPrices
            .Where(price => price.Id == subscription.BillingPlanPriceId).Select(price => price.BillingRegionId).SingleAsync();
        context.BillingPlanPriceGateways.Add(new BillingPlanPriceGateway
        {
            Id = Guid.NewGuid(), BillingPlanPriceId = subscription.BillingPlanPriceId, BillingGatewayId = gatewayId
        });
        await context.SaveChangesAsync();
        return (regionId, subscription);
    }

    // Makes the subscription current and renewing in 5 days, priced in the region, with an unpaid invoice that has a Stripe payment in progress.
    private async Task SeedRenewalWithPendingPaymentAsync(TenantSubscription subscription, Guid regionId, Guid gatewayId)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(entity => entity.Id == subscription.Id);
        saved.IsCurrent = true;
        saved.CurrentPeriodStart = today.AddDays(-25);
        saved.CurrentPeriodEnd = today.AddDays(5);
        context.SubscriptionPlanPrices.Add(new SubscriptionPlanPrice
        {
            Id = Guid.NewGuid(), TenantId = subscription.TenantId, TenantSubscriptionId = subscription.Id,
            BillingRegionId = regionId, Currency = Currency.PKR, Amount = 5000m, Interval = BillingInterval.Monthly
        });
        var invoice = NewInvoice(subscription, InvoiceKind.Renewal);
        context.BillingInvoices.Add(invoice);
        context.BillingInvoicePayments.Add(new BillingInvoicePayment
        {
            Id = Guid.NewGuid(), TenantId = subscription.TenantId, BillingInvoiceId = invoice.Id, BillingGatewayId = gatewayId,
            Amount = 0m, Currency = Currency.PKR, Status = PaymentStatus.Pending, CreatedAt = DateTime.UtcNow,
            ExternalPaymentId = $"cs_{Marker()}"
        });
        await context.SaveChangesAsync();
    }

    private async Task<Guid> AddInactiveGatewayAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var gateway = new BillingGateway { Id = Guid.NewGuid(), Code = $"retired-{Marker()}", Name = "Retired Pay", IsActive = false };
        context.BillingGateways.Add(gateway);
        await context.SaveChangesAsync();
        return gateway.Id;
    }

    private static string Marker() => Guid.NewGuid().ToString("N")[..10];

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}

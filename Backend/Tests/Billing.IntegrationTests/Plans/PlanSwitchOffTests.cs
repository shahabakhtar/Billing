using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities.Billing;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Invoices;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class PlanSwitchOffTests
{
    private readonly BillingApiFactory _factory;

    public PlanSwitchOffTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SwitchingOff_EndsTrials_CancelsUnpaid_CancelsExtras_AndStopsRenewals()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);

        var trial = await SeedSubscriptionAsync(planId, SubscriptionStatus.Trialing, trialUsed: true);
        var trialInvoice = await SeedInvoiceAsync(trial, InvoiceKind.First, InvoiceStatus.Open);
        var trialPayment = await SeedPaymentAsync(trialInvoice, PaymentStatus.Pending);

        var unpaid = await SeedSubscriptionAsync(planId, SubscriptionStatus.Pending);
        var renewal = await SeedInvoiceAsync(unpaid, InvoiceKind.Renewal, InvoiceStatus.Overdue);

        var active = await SeedSubscriptionAsync(planId, SubscriptionStatus.Active);
        var paid = await SeedInvoiceAsync(active, InvoiceKind.Renewal, InvoiceStatus.Paid);
        var extras = await SeedInvoiceAsync(active, InvoiceKind.Extras, InvoiceStatus.Open);

        using var impact = await admin.GetAsync($"/api/admin/plans/{planId}/switch-off-impact");
        var counts = await DataAsync(impact);
        Assert.Equal(1, counts.GetProperty("trialsEnded").GetInt32());
        Assert.Equal(1, counts.GetProperty("subscriptionsCancelled").GetInt32());
        Assert.Equal(1, counts.GetProperty("planInvoicesCancelled").GetInt32());
        Assert.Equal(1, counts.GetProperty("extrasInvoicesCancelled").GetInt32());
        Assert.Equal(1, counts.GetProperty("subscriptionsNotRenewing").GetInt32());
        Assert.Equal(1, counts.GetProperty("paymentsFailed").GetInt32());

        using var switchedOff = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-off", new { reason = "Replaced by Business 2027" });
        Assert.Equal(HttpStatusCode.OK, switchedOff.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        const string reason = "Plan switched off: Replaced by Business 2027";
        Assert.False((await context.BillingPlans.SingleAsync(plan => plan.Id == planId)).IsActive);

        var subscriptions = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(subscription => subscription.BillingPlanVersion.BillingPlanId == planId).ToDictionaryAsync(subscription => subscription.Id);
        Assert.Equal(SubscriptionStatus.Cancelled, subscriptions[trial.Id].Status);
        Assert.Equal(SubscriptionCancellationReason.StoppedByAdmin, subscriptions[trial.Id].CancellationReason);
        Assert.False(subscriptions[trial.Id].IsCurrent);
        Assert.Equal(reason, subscriptions[trial.Id].StatusReason);
        Assert.Equal(SubscriptionStatus.Cancelled, subscriptions[unpaid.Id].Status);
        Assert.Equal(SubscriptionCancellationReason.StoppedByAdmin, subscriptions[unpaid.Id].CancellationReason);
        Assert.NotNull(subscriptions[unpaid.Id].CancelledAt);
        Assert.False(subscriptions[unpaid.Id].IsCurrent);
        Assert.Equal(SubscriptionStatus.Active, subscriptions[active.Id].Status);
        Assert.True(subscriptions[active.Id].IsCurrent);
        Assert.NotNull(subscriptions[active.Id].RenewalStoppedAt);
        Assert.Equal(reason, subscriptions[active.Id].RenewalStoppedReason);

        var invoices = await context.BillingInvoices.IgnoreQueryFilters().AsNoTracking()
            .Where(invoice => subscriptions.Keys.Contains(invoice.TenantSubscriptionId)).ToDictionaryAsync(invoice => invoice.Id);
        Assert.Equal(InvoiceStatus.Cancelled, invoices[trialInvoice.Id].Status);
        Assert.NotNull(invoices[trialInvoice.Id].CancelledBy);
        Assert.Equal(InvoiceStatus.Cancelled, invoices[renewal.Id].Status);
        Assert.Equal(reason, invoices[renewal.Id].StatusReason);
        Assert.NotNull(invoices[renewal.Id].CancelledBy);
        Assert.Equal(InvoiceStatus.Cancelled, invoices[extras.Id].Status);
        Assert.Equal(InvoiceStatus.Paid, invoices[paid.Id].Status);

        var payment = await context.BillingInvoicePayments.IgnoreQueryFilters().AsNoTracking().SingleAsync(entity => entity.Id == trialPayment.Id);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(reason, payment.FailureReason);

        var organization = await context.Organizations.AsNoTracking().SingleAsync(entity => entity.Id == trial.TenantId);
        Assert.Null(organization.TrialUsedAt);
    }

    [Fact]
    public async Task SwitchingOff_NeedsAReason_APublishedPlan_AndTheLatestVersion()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);
        var draft = await PlanPublishTests.CreateCompletePlanAsync(_factory, admin);

        using var blank = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-off", new { reason = "  " });
        using var tooLong = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-off", new { reason = new string('x', 501) });
        using var notPublished = await admin.PostAsJsonAsync($"/api/admin/plans/{draft.Id}/switch-off", new { reason = "Test" });
        using var stale = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-off", new { reason = "Test", rowVersion = 1u });

        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal("Reason", (await ErrorsAsync(blank))[0].GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, notPublished.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, stale.StatusCode);
        Assert.Equal("RowVersion", (await ErrorsAsync(stale))[0].GetProperty("key").GetString());

        using var scope = _factory.Services.CreateScope();
        Assert.True((await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlans.SingleAsync(plan => plan.Id == planId)).IsActive);
    }

    [Fact]
    public async Task SwitchingBackOn_PutsThePlanOnSale_AndRestoresNothing()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);
        var unpaid = await SeedSubscriptionAsync(planId, SubscriptionStatus.Pending);
        var renewal = await SeedInvoiceAsync(unpaid, InvoiceKind.Renewal, InvoiceStatus.Overdue);
        (await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-off", new { reason = "Test" })).EnsureSuccessStatusCode();

        using var switchedOn = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-on", new { });

        Assert.Equal(HttpStatusCode.OK, switchedOn.StatusCode);
        Assert.True((await DataAsync(switchedOn)).GetProperty("isActive").GetBoolean());
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(SubscriptionStatus.Cancelled, (await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(entity => entity.Id == unpaid.Id)).Status);
        Assert.Equal(InvoiceStatus.Cancelled, (await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(entity => entity.Id == renewal.Id)).Status);
    }

    [Fact]
    public async Task SwitchingBackOn_IsRefused_WhenThePlanFailsThePublishCheck()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);
        (await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-off", new { reason = "Test" })).EnsureSuccessStatusCode();
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanPrices
                .Where(price => price.Version.BillingPlanId == planId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(price => price.IsActive, false));
        }

        using var switchedOn = await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-on", new { });

        Assert.Equal(HttpStatusCode.BadRequest, switchedOn.StatusCode);
        Assert.Equal("Prices", (await ErrorsAsync(switchedOn))[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task SwitchingOffAndOn_NeedPublishPlans()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await CreatePublishedPlanAsync(admin);
        var editor = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansUpdate);

        using var impact = await editor.GetAsync($"/api/admin/plans/{planId}/switch-off-impact");
        using var off = await editor.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-off", new { reason = "Test" });
        using var on = await editor.PostAsJsonAsync($"/api/admin/plans/{planId}/switch-on", new { });

        Assert.Equal(HttpStatusCode.Forbidden, impact.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, off.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, on.StatusCode);
    }

    private async Task<Guid> CreatePublishedPlanAsync(HttpClient admin)
    {
        var plan = await PlanPublishTests.CreateCompletePlanAsync(_factory, admin);
        (await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { })).EnsureSuccessStatusCode();
        return plan.Id;
    }

    private async Task<TenantSubscription> SeedSubscriptionAsync(Guid planId, SubscriptionStatus status, bool trialUsed = false)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var price = await context.BillingPlanPrices.AsNoTracking().FirstAsync(entity => entity.Version.BillingPlanId == planId && entity.IsActive);
        var organizationId = Guid.NewGuid();
        context.Organizations.Add(new Organization
        {
            Id = organizationId,
            Name = $"Org {organizationId:N}",
            Slug = $"org-{organizationId:N}",
            CreatedAt = DateTime.UtcNow,
            TrialUsedAt = trialUsed ? DateTime.UtcNow : null
        });
        var subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = organizationId,
            BillingPlanVersionId = price.BillingPlanVersionId,
            BillingPlanPriceId = price.Id,
            CountryCode = "PK",
            Status = status,
            IsCurrent = true,
            StartedAt = DateTime.UtcNow,
            CurrentPeriodStart = new DateOnly(2027, 1, 1),
            CurrentPeriodEnd = new DateOnly(2027, 2, 1),
            CreatedAt = DateTime.UtcNow
        };
        context.TenantSubscriptions.Add(subscription);
        await context.SaveChangesAsync();
        subscription.BillingPlanPrice = price;
        return subscription;
    }

    private async Task<BillingInvoice> SeedInvoiceAsync(TenantSubscription subscription, InvoiceKind kind, InvoiceStatus status)
    {
        var invoice = InvoiceStructureTests.NewInvoice(subscription, kind);
        invoice.Status = status;
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.BillingInvoices.Add(invoice);
        await context.SaveChangesAsync();
        return invoice;
    }

    private async Task<BillingInvoicePayment> SeedPaymentAsync(BillingInvoice invoice, PaymentStatus status)
    {
        var payment = new BillingInvoicePayment
        {
            Id = Guid.NewGuid(),
            TenantId = invoice.TenantId,
            BillingInvoiceId = invoice.Id,
            BillingGatewayId = invoice.BillingGatewayId!.Value,
            Amount = 5000m,
            Currency = Currency.PKR,
            Status = status,
            CreatedAt = DateTime.UtcNow
        };
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.BillingInvoicePayments.Add(payment);
        await context.SaveChangesAsync();
        return payment;
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }

    private static async Task<List<JsonElement>> ErrorsAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors").EnumerateArray().Select(error => error.Clone()).ToList();
    }
}

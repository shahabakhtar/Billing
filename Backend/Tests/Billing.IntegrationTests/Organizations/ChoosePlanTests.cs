using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

[Collection(ApiCollection.Name)]
public class ChoosePlanTests
{
    private readonly BillingApiFactory _factory;

    public ChoosePlanTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Restart_GivesACancelledOrganizationANewCurrentSubscription_PendingWithNoTrial()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var trialPlanId = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var organizationId = await CreateAndCancelAsync(admin, trialPlanId);
        // Chosen with trial days of its own, to prove the trial is never given again on a restart.
        var restartPlanId = await PublishedPlanAsync(_factory, admin, trialDays: 10);

        using var response = await admin.PostAsJsonAsync(
            $"/api/admin/organizations/{organizationId}/choose-plan", new { planId = restartPlanId, extras = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal("Pending", data.GetProperty("subscriptionStatus").GetString());
        Assert.True(data.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("First", data.GetProperty("invoiceKind").GetString());
        Assert.Equal(Today.AddDays(7), DateOnly.Parse(data.GetProperty("dueOn").GetString()!));

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var current = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.TenantId == organizationId && item.IsCurrent);
        Assert.Equal(SubscriptionStatus.Pending, current.Status);
        Assert.Null(current.TrialEndsAt);
        var allForTenant = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(item => item.TenantId == organizationId);
        Assert.Equal(2, allForTenant);
    }

    [Fact]
    public async Task ChoosingAgain_WhilePending_CreatesASecondPendingSubscriptionAlongsideTheFirst()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var firstPlanId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, firstPlanId);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await admin.PostAsJsonAsync(
            $"/api/admin/organizations/{created.OrganizationId}/choose-plan", new { planId = otherPlanId, extras = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal("Pending", data.GetProperty("subscriptionStatus").GetString());
        Assert.False(data.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("PlanChange", data.GetProperty("invoiceKind").GetString());

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscriptions = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.TenantId == created.OrganizationId).ToListAsync();
        Assert.Equal(2, subscriptions.Count);
        Assert.All(subscriptions, item => Assert.Equal(SubscriptionStatus.Pending, item.Status));
        Assert.Single(subscriptions, item => item.IsCurrent);
    }

    [Fact]
    public async Task PayingTheSecondPendingInvoice_CancelsTheFirstSubscriptionAndItsInvoice()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var firstPlanId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, firstPlanId);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);
        var choose = await DataAsync(await admin.PostAsJsonAsync(
            $"/api/admin/organizations/{created.OrganizationId}/choose-plan", new { planId = otherPlanId, extras = Array.Empty<object>() }));
        var secondInvoiceId = choose.GetProperty("invoiceId").GetGuid();

        using var form = new MultipartFormDataContent { { new StringContent(Today.ToString("yyyy-MM-dd")), "PaymentDate" } };
        using var payment = await admin.PostAsync($"/api/admin/invoices/{secondInvoiceId}/payments", form);
        Assert.True(payment.IsSuccessStatusCode, await payment.Content.ReadAsStringAsync());

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscriptions = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.TenantId == created.OrganizationId).ToListAsync();
        var paid = Assert.Single(subscriptions, item => item.Id != created.SubscriptionId);
        Assert.True(paid.IsCurrent);
        Assert.Equal(SubscriptionStatus.Active, paid.Status);
        var original = Assert.Single(subscriptions, item => item.Id == created.SubscriptionId);
        Assert.False(original.IsCurrent);
        Assert.Equal(SubscriptionStatus.Cancelled, original.Status);
        Assert.Equal(SubscriptionCancellationReason.PlanChanged, original.CancellationReason);

        var originalInvoice = await context.BillingInvoices.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.TenantSubscriptionId == created.SubscriptionId);
        Assert.Equal(InvoiceStatus.Cancelled, originalInvoice.Status);
    }

    [Fact]
    public async Task ChoosingAPlan_ForAnActiveSubscription_IsRefused_NotBuiltYet()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var firstPlanId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, firstPlanId);
        using var form = new MultipartFormDataContent { { new StringContent(Today.ToString("yyyy-MM-dd")), "PaymentDate" } };
        (await admin.PostAsync($"/api/admin/invoices/{created.InvoiceId}/payments", form)).EnsureSuccessStatusCode();
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await admin.PostAsJsonAsync(
            $"/api/admin/organizations/{created.OrganizationId}/choose-plan", new { planId = otherPlanId, extras = Array.Empty<object>() });

        Assert.False(response.IsSuccessStatusCode);
        Assert.Contains("isn't built yet", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TheDayAfterItsDueDate_AnUnpaidPlanChangeInvoiceExpires_AndItsSubscriptionIsCancelled()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var firstPlanId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, firstPlanId);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);
        var choose = await DataAsync(await admin.PostAsJsonAsync(
            $"/api/admin/organizations/{created.OrganizationId}/choose-plan", new { planId = otherPlanId, extras = Array.Empty<object>() }));
        var secondSubscriptionId = choose.GetProperty("subscriptionId").GetGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.TenantSubscriptionId == secondSubscriptionId);
            invoice.DueOn = Today.AddDays(-1);
            invoice.OriginalDueOn = invoice.DueOn;
            await context.SaveChangesAsync();
        }

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices();

        using var read = _factory.Services.CreateScope();
        var readContext = read.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondSubscription = await readContext.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.Id == secondSubscriptionId);
        Assert.Equal(SubscriptionStatus.Cancelled, secondSubscription.Status);
        Assert.Equal(SubscriptionCancellationReason.NotPaid, secondSubscription.CancellationReason);
        var firstSubscription = await readContext.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.Id == created.SubscriptionId);
        Assert.True(firstSubscription.IsCurrent);
        Assert.Equal(SubscriptionStatus.Pending, firstSubscription.Status);
    }

    private sealed record Created(Guid OrganizationId, Guid SubscriptionId, Guid InvoiceId);

    private async Task<Created> CreateAsync(HttpClient admin, Guid planId)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Choose Plan Co", NewEmail()));
        var data = await DataAsync(response);
        var organizationId = data.GetProperty("id").GetGuid();
        var subscriptionId = data.GetProperty("subscriptionId").GetGuid();
        var invoiceId = data.GetProperty("invoiceId").GetGuid();
        return new Created(organizationId, subscriptionId, invoiceId);
    }

    private async Task<Guid> CreateAndCancelAsync(HttpClient admin, Guid planId)
    {
        var created = await CreateAsync(admin, planId);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.Id == created.InvoiceId);
        var due = Today.AddDays(-15);
        invoice.DueOn = due;
        invoice.OriginalDueOn = due;
        await context.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices();
        return created.OrganizationId;
    }
}

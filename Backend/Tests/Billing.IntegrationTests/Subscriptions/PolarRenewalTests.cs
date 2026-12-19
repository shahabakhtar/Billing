using System.Net.Http.Json;
using Billing.Application.Abstractions;
using Billing.Application.Services;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;
using Billing.IntegrationTests.Infrastructure;

namespace Billing.IntegrationTests.Subscriptions;

[Collection(ApiCollection.Name)]
public class PolarRenewalTests
{
    private readonly BillingApiFactory _factory;
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(10);

    public PolarRenewalTests(BillingApiFactory factory)
    {
        _factory = factory;
        // Reset fake between tests (xUnit runs these serially in the same collection)
        _factory.Polar.HasSavedCard = false;
        _factory.Polar.ChargeResult = new PolarChargeResult(true, false, false, null);
        _factory.Polar.ThrowOnCharge = false;
        _factory.Polar.ChargedInvoiceIds.Clear();
        _factory.Polar.CreatedCustomerIds.Clear();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    // ── No saved card — Cash path ─────────────────────────────────────────────

    [Fact]
    public async Task ARenewal_WhenNoSavedCard_IssuedAtCashPrice_AndEmailedAPayLink()
    {
        _factory.Polar.HasSavedCard = false;

        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await EndCycleAsync(org);

        await RenewAsync();

        var current = await ReadAsync(org);
        var invoice = RenewalInvoice(current);
        Assert.Equal(SubscriptionStatus.Grace, current.Status);
        Assert.Equal(InvoiceStatus.Open, invoice.Status);

        // No off-session charge was attempted
        Assert.Empty(_factory.Polar.ChargedInvoiceIds);

        // Invoice email sent
        await ProcessEmailsAsync();
        var email = await _factory.Mailpit.WaitForMessageToAsync(org.OwnerEmail, MailTimeout);
        Assert.NotNull(email);
    }

    // ── Saved card — off-session succeeds ─────────────────────────────────────

    [Fact]
    public async Task ARenewal_WhenSavedCardAndChargeSucceeds_InvoiceStaysOpen_AwaitingWebhook()
    {
        _factory.Polar.HasSavedCard = true;
        _factory.Polar.ChargeResult = new PolarChargeResult(true, false, false, null);

        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await SetPolarCustomerIdAsync(org.OrganizationId);
        await EndCycleAsync(org);

        await RenewAsync();

        var current = await ReadAsync(org);
        var invoice = RenewalInvoice(current);

        // Off-session charge was attempted
        Assert.Contains(invoice.Id, _factory.Polar.ChargedInvoiceIds);

        // Invoice is still Open — only the order.paid webhook activates it
        Assert.Equal(InvoiceStatus.Open, invoice.Status);
        Assert.Equal(SubscriptionStatus.Grace, current.Status);
    }

    // ── Card declined ─────────────────────────────────────────────────────────

    [Fact]
    public async Task ARenewal_WhenCardDeclined_InvoiceStaysOpen_AndSendsPaymentFailedEmail()
    {
        _factory.Polar.HasSavedCard = true;
        _factory.Polar.ChargeResult = new PolarChargeResult(false, false, false, null);

        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await SetPolarCustomerIdAsync(org.OrganizationId);
        await EndCycleAsync(org);

        await RenewAsync();

        var current = await ReadAsync(org);
        Assert.Equal(InvoiceStatus.Open, RenewalInvoice(current).Status);

        await ProcessEmailsAsync();
        var email = await _factory.Mailpit.WaitForMessageToAsync(org.OwnerEmail, MailTimeout);
        Assert.NotNull(email);
        Assert.Contains("could not be processed", email.Subject, StringComparison.OrdinalIgnoreCase);
    }

    // ── 3DS required ─────────────────────────────────────────────────────────

    [Fact]
    public async Task ARenewal_When3DSRequired_InvoiceStaysOpen_AndSendsActionRequiredEmail()
    {
        _factory.Polar.HasSavedCard = true;
        _factory.Polar.ChargeResult = new PolarChargeResult(false, true, false,
            "https://sandbox.polar.sh/testorg/portal/orders/ord_123/pay");

        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await SetPolarCustomerIdAsync(org.OrganizationId);
        await EndCycleAsync(org);

        await RenewAsync();

        var current = await ReadAsync(org);
        Assert.Equal(InvoiceStatus.Open, RenewalInvoice(current).Status);

        await ProcessEmailsAsync();
        var email = await _factory.Mailpit.WaitForMessageToAsync(org.OwnerEmail, MailTimeout);
        Assert.NotNull(email);
        Assert.Contains("action required", email.Subject, StringComparison.OrdinalIgnoreCase);
    }

    // ── Gateway flag missing ──────────────────────────────────────────────────

    [Fact]
    public async Task ARenewal_WhenGatewayFlagMissing_FallsBackToInvoiceEmail()
    {
        _factory.Polar.HasSavedCard = true;
        _factory.Polar.ChargeResult = new PolarChargeResult(false, false, true, null);

        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await SetPolarCustomerIdAsync(org.OrganizationId);
        await EndCycleAsync(org);

        await RenewAsync();

        await ProcessEmailsAsync();
        var email = await _factory.Mailpit.WaitForMessageToAsync(org.OwnerEmail, MailTimeout);
        // Falls back: an email is sent, but it is not a "could not be processed" or "action required" email
        Assert.NotNull(email);
        Assert.DoesNotContain("could not be processed", email.Subject, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("action required", email.Subject, StringComparison.OrdinalIgnoreCase);
    }

    // ── Polar HTTP failure ────────────────────────────────────────────────────

    [Fact]
    public async Task ARenewal_WhenPolarThrows_FallsBackToInvoiceEmail()
    {
        _factory.Polar.HasSavedCard = true;
        _factory.Polar.ThrowOnCharge = true;

        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await SetPolarCustomerIdAsync(org.OrganizationId);
        await EndCycleAsync(org);

        await RenewAsync();

        var current = await ReadAsync(org);
        Assert.Equal(SubscriptionStatus.Grace, current.Status);
        Assert.Equal(InvoiceStatus.Open, RenewalInvoice(current).Status);

        await ProcessEmailsAsync();
        var email = await _factory.Mailpit.WaitForMessageToAsync(org.OwnerEmail, MailTimeout);
        Assert.NotNull(email);
    }

    // ── Plan switched off ─────────────────────────────────────────────────────

    [Fact]
    public async Task ARenewal_WhenPlanSwitchedOff_CancelsSubscription_AndEmailsOwner()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.BillingPlans
                .Where(plan => plan.Id == org.PlanId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(plan => plan.IsActive, false));
        }

        await EndCycleAsync(org);

        await RenewAsync();

        var current = await ReadAsync(org);
        Assert.Equal(SubscriptionStatus.Cancelled, current.Status);
        Assert.Equal(SubscriptionCancellationReason.StoppedByAdmin, current.CancellationReason);

        await ProcessEmailsAsync();
        var email = await _factory.Mailpit.WaitForMessageToAsync(org.OwnerEmail, MailTimeout);
        Assert.NotNull(email);
        Assert.Contains("subscription has ended", email.Subject, StringComparison.OrdinalIgnoreCase);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private sealed record Org(Guid OrganizationId, Guid PlanId, string OwnerEmail);

    private async Task<Org> PaidOrganizationAsync(HttpClient admin)
    {
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations",
            Request(planId, "Polar Co", ownerEmail, []));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();

        Guid invoiceId;
        using (var scope = _factory.Services.CreateScope())
            invoiceId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices
                .IgnoreQueryFilters()
                .Where(invoice => invoice.TenantId == organizationId)
                .Select(invoice => invoice.Id)
                .SingleAsync();

        using var form = new System.Net.Http.MultipartFormDataContent
        {
            { new System.Net.Http.StringContent(Today.ToString("yyyy-MM-dd")), "PaymentDate" }
        };
        (await admin.PostAsync($"/api/admin/invoices/{invoiceId}/payments", form)).EnsureSuccessStatusCode();

        // Add Polar price after the initial Cash invoice is paid so renewal uses it
        await AddPolarPriceAsync(planId);

        return new Org(organizationId, planId, ownerEmail);
    }

    private async Task SetPolarCustomerIdAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Organizations
            .IgnoreQueryFilters()
            .Where(org => org.Id == organizationId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(org => org.PolarCustomerId, $"polar_cu_{organizationId:N}"));
    }

    private async Task EndCycleAsync(Org org)
    {
        using var scope = _factory.Services.CreateScope();
        var end = Today;
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions
            .IgnoreQueryFilters()
            .Where(s => s.TenantId == org.OrganizationId && s.IsCurrent)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.CurrentPeriodStart, end.AddDays(-31))
                .SetProperty(s => s.CurrentPeriodEnd, end));
    }

    private async Task<int> RenewAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RenewalService>().RenewDueSubscriptions();
    }

    private async Task ProcessEmailsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>();
        // One call sends a limited batch, and other tests leave emails in the queue.
        while (await processor.ProcessDueAsync(default) > 0) { }
    }

    private static BillingInvoice RenewalInvoice(TenantSubscription subscription) =>
        subscription.Invoices
            .Where(invoice => invoice.Kind == InvoiceKind.Renewal)
            .OrderByDescending(invoice => invoice.IssuedAt)
            .First();

    private async Task<TenantSubscription> ReadAsync(Org org)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Include(s => s.Invoices).ThenInclude(invoice => invoice.Lines)
            .SingleAsync(s => s.TenantId == org.OrganizationId);
    }
    private async Task AddPolarPriceAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var versionId = await context.BillingPlanVersions
            .Where(v => v.BillingPlanId == planId)
            .Select(v => v.Id).SingleAsync();
        var regionId = await context.BillingRegions
            .Where(r => r.IsDefault).Select(r => r.Id).SingleAsync();
        var polarGatewayId = await context.BillingGateways
            .Where(g => g.Code == BillingGateways.Polar).Select(g => g.Id).SingleAsync();
        context.BillingPlanPrices.Add(new BillingPlanPrice
        {
            Id = Guid.NewGuid(),
            BillingPlanVersionId = versionId,
            BillingRegionId = regionId,
            BillingGatewayId = polarGatewayId,
            Currency = Currency.PKR,
            Amount = 1000m,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }
}

using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Subscriptions;

[Collection(ApiCollection.Name)]
public class SubscriptionLifecycleTests
{
    private readonly BillingApiFactory _factory;

    public SubscriptionLifecycleTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Theory]
    [InlineData(14, SubscriptionStatus.Trialing)]
    [InlineData(0, SubscriptionStatus.Pending)]
    public async Task OnTheDueDate_NothingMoves(int trialDays, SubscriptionStatus status)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, trialDays);
        await DueDaysAgoAsync(created, 0);

        await RunJobAsync();

        var (invoice, subscription) = await ReadAsync(created);
        Assert.Equal((InvoiceStatus.Open, status, true), (invoice.Status, subscription.Status, subscription.IsCurrent));
    }

    [Theory]
    [InlineData(14)]
    [InlineData(0)]
    public async Task AfterTheDueDate_TheInvoiceIsOverdue_AndTheSubscriptionPending_Once(int trialDays)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, trialDays);
        await DueDaysAgoAsync(created, 1);

        await RunJobAsync();
        var (invoice, subscription) = await ReadAsync(created);
        await RunJobAsync();
        var (again, stillThe) = await ReadAsync(created);

        Assert.Equal((InvoiceStatus.Overdue, SubscriptionStatus.Pending, true), (invoice.Status, subscription.Status, subscription.IsCurrent));
        Assert.Equal((invoice.Version, subscription.Version), (again.Version, stillThe.Version));
    }

    [Fact]
    public async Task ThroughTheRecordingBuffer_TheInvoiceStaysOverdue()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        await DueDaysAgoAsync(created, 33);

        await RunJobAsync();

        var (invoice, subscription) = await ReadAsync(created);
        Assert.Equal((InvoiceStatus.Overdue, SubscriptionStatus.Pending), (invoice.Status, subscription.Status));
    }

    [Fact]
    public async Task AfterIt_TheInvoiceExpires_AndTheSubscriptionIsCancelledWithItsWaitingExtras()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, trialDays: 14,
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);
        await DueDaysAgoAsync(created, 34);

        // Straight from Open, as after the job has not run for a while.
        await RunJobAsync();

        var (invoice, subscription) = await ReadAsync(created);
        Assert.Equal(InvoiceStatus.Expired, invoice.Status);
        Assert.Equal(SubscriptionStatus.Cancelled, subscription.Status);
        Assert.Equal(SubscriptionCancellationReason.NotPaid, subscription.CancellationReason);
        Assert.False(subscription.IsCurrent);
        Assert.NotNull(subscription.CancelledAt);
        Assert.NotNull(subscription.EndedAt);
        Assert.Equal(FeatureAdjustmentStatus.Cancelled, Assert.Single(subscription.FeatureAdjustments).Status);

        var details = await DataAsync(await admin.GetAsync($"/api/admin/organizations/{created.OrganizationId}"));
        Assert.Equal("Cancelled", details.GetProperty("subscription").GetProperty("status").GetString());
        Assert.Equal("NotPaid", details.GetProperty("subscription").GetProperty("cancellationReason").GetString());
        Assert.False(details.TryGetProperty("nextInvoice", out var owed) && owed.ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public async Task APaymentMadeInTime_CanBeRecordedInTheBuffer_AndTheJobThenLeavesIt()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        await DueDaysAgoAsync(created, 31);
        await RunJobAsync();

        using var form = new MultipartFormDataContent { { new StringContent(Today.AddDays(-1).ToString("yyyy-MM-dd")), "PaymentDate" } };
        (await admin.PostAsync($"/api/admin/invoices/{created.InvoiceId}/payments", form)).EnsureSuccessStatusCode();
        await DueDaysAgoAsync(created, 40);
        await RunJobAsync();

        var (invoice, subscription) = await ReadAsync(created);
        Assert.Equal((InvoiceStatus.Paid, SubscriptionStatus.Active, true), (invoice.Status, subscription.Status, subscription.IsCurrent));
    }

    [Fact]
    public async Task APaymentMadeDuringTheTrial_ButRecordedAfterIt_StillEndsTheTrial()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, trialDays: 14);
        await DueDaysAgoAsync(created, 1);
        await RunJobAsync();

        var options = await DataAsync(await admin.GetAsync(
            $"/api/admin/invoices/{created.InvoiceId}/payment-options?paymentDate={Today.AddDays(-2):yyyy-MM-dd}"));

        Assert.True(options.GetProperty("endsTrial").GetBoolean());
    }

    private sealed record Created(Guid OrganizationId, Guid InvoiceId);

    private async Task<Created> CreateAsync(HttpClient admin, int trialDays = 0, object[]? extras = null)
    {
        var planId = await PublishedPlanAsync(_factory, admin, trialDays);
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Late Co", NewEmail(), extras));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();

        using var scope = _factory.Services.CreateScope();
        var invoiceId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
            .Where(invoice => invoice.TenantId == organizationId)
            .Select(invoice => invoice.Id)
            .SingleAsync();
        return new Created(organizationId, invoiceId);
    }

    // Stands in for time passing: moves the invoice's dates (and any trial end) into the past.
    private async Task DueDaysAgoAsync(Created created, int days)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.Id == created.InvoiceId);
        var due = Today.AddDays(-days);
        invoice.DueOn = due;
        invoice.OriginalDueOn = due;
        invoice.IssuedAt = due.AddDays(-14).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(item => item.Id == invoice.TenantSubscriptionId);
        if (subscription.Status == SubscriptionStatus.Trialing)
            subscription.TrialEndsAt = due.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        await context.SaveChangesAsync();
    }

    private async Task RunJobAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices();
    }

    private async Task<(BillingInvoice, TenantSubscription)> ReadAsync(Created created)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == created.InvoiceId);
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking().Include(item => item.FeatureAdjustments)
            .SingleAsync(item => item.Id == invoice.TenantSubscriptionId);
        return (invoice, subscription);
    }
}

using System.Net.Http.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Subscriptions;

[Collection(ApiCollection.Name)]
public class RenewalTests
{
    private readonly BillingApiFactory _factory;

    public RenewalTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task ACycleThatHasEnded_IsRenewed_WithItsHeldExtras_AnEmailedInvoice_AndGrace()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin, extras: 5);
        await EndCycleAsync(org, daysAgo: 0);

        Assert.Equal(1, await RenewAsync());

        var (previous, current) = await ReadAsync(org);
        Assert.Equal(SubscriptionStatus.Renewed, previous.Status);
        Assert.False(previous.IsCurrent);
        Assert.NotNull(previous.EndedAt);
        Assert.Equal((SubscriptionStatus.Grace, true, previous.Id), (current.Status, current.IsCurrent, current.ReplacedSubscriptionId));
        Assert.Equal((Today, BillingPeriod.NextStart(Today, BillingInterval.Monthly)), (current.CurrentPeriodStart, current.CurrentPeriodEnd));
        Assert.Null(current.TrialEndsAt);

        var invoice = Assert.Single(current.Invoices);
        Assert.Equal((InvoiceKind.Renewal, InvoiceStatus.Open), (invoice.Kind, invoice.Status));
        Assert.Equal(Today.AddDays(RenewalTerms.GraceDays), invoice.DueOn);
        Assert.Equal((current.CurrentPeriodStart, current.CurrentPeriodEnd), (invoice.PeriodStart, invoice.PeriodEnd));
        Assert.StartsWith($"INV-{DateTime.UtcNow.Year}-", invoice.Number);
        Assert.Equal([InvoiceLineType.Plan, InvoiceLineType.ExtraUnits], invoice.Lines.OrderBy(line => line.SortOrder).Select(line => line.LineType));
        var extraLine = invoice.Lines.Single(line => line.LineType == InvoiceLineType.ExtraUnits);
        Assert.Equal(5, extraLine.Quantity);
        Assert.Equal(invoice.Total, invoice.Lines.Sum(line => line.LineTotal));

        // Extras the customer holds keep working from the first day, even though the invoice is unpaid.
        var extra = Assert.Single(current.FeatureAdjustments);
        Assert.Equal((FeatureAdjustmentStatus.Active, 5, invoice.Id), (extra.Status, extra.Quantity, extra.BillingInvoiceId));

        using var scope = _factory.Services.CreateScope();
        var email = await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.AsNoTracking()
            .SingleAsync(message => message.AttachedInvoiceId == invoice.Id);
        Assert.Equal(org.OwnerEmail, email.ToEmail);
        Assert.Contains(invoice.Number, email.HtmlBody);

        Assert.Equal(0, await RenewAsync());
    }

    [Fact]
    public async Task ACycleThatHasNotEnded_IsLeftAlone()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await EndCycleAsync(org, daysAgo: -1);

        await RenewAsync();

        var (previous, current) = await ReadAsync(org);
        Assert.Equal(previous.Id, current.Id);
        Assert.Equal(SubscriptionStatus.Active, current.Status);
    }

    [Fact]
    public async Task APlanThatNowAllowsFewerExtras_LowersThem_AndStillRenews()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin, extras: 5);
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanFeatures
                .Where(feature => feature.PlanApplication.Version.BillingPlanId == org.PlanId && feature.ApplicationFeatureId == ApplicationFeatures.TimeLinksUsersId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(feature => feature.MaxAdditionalQuantity, 3).SetProperty(feature => feature.AdditionalQuantityStep, 1));
        }
        await EndCycleAsync(org, daysAgo: 0);

        await RenewAsync();

        var (_, current) = await ReadAsync(org);
        var line = Assert.Single(current.Invoices.Single().Lines, line => line.LineType == InvoiceLineType.ExtraUnits);
        Assert.Equal(3, line.Quantity);
        Assert.Contains("you held 5", line.Description);
        Assert.Equal(SubscriptionStatus.Grace, current.Status);
    }

    [Theory]
    [InlineData("plan-off", SubscriptionCancellationReason.PlanUnavailable)]
    [InlineData("renewal-stopped", SubscriptionCancellationReason.StoppedByAdmin)]
    [InlineData("organization-off", SubscriptionCancellationReason.StoppedByAdmin)]
    public async Task APlanThatCannotBeRenewed_CancelsAtTheCycleEnd_WithItsReason(string why, SubscriptionCancellationReason reason)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (why == "plan-off")
                await context.BillingPlans.Where(plan => plan.Id == org.PlanId).ExecuteUpdateAsync(setters => setters.SetProperty(plan => plan.IsActive, false));
            else if (why == "renewal-stopped")
                await context.TenantSubscriptions.IgnoreQueryFilters().Where(item => item.TenantId == org.OrganizationId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RenewalStoppedAt, DateTime.UtcNow));
            else
                await context.Organizations.Where(item => item.Id == org.OrganizationId).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsActive, false));
        }
        await EndCycleAsync(org, daysAgo: 0);

        await RenewAsync();

        using var check = _factory.Services.CreateScope();
        var subscription = await check.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.TenantId == org.OrganizationId);
        Assert.Equal((SubscriptionStatus.Cancelled, reason, false), (subscription.Status, subscription.CancellationReason, subscription.IsCurrent));
    }

    [Fact]
    public async Task ARenewalThatCostsNothing_IsPaidAtOnce_AndActive()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanPrices
                .Where(price => price.Version.BillingPlanId == org.PlanId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(price => price.Amount, 0m));
        }
        await EndCycleAsync(org, daysAgo: 0);

        await RenewAsync();

        var (_, current) = await ReadAsync(org);
        Assert.Equal(SubscriptionStatus.Active, current.Status);
        Assert.Equal((InvoiceStatus.Paid, 0m), (current.Invoices.Single().Status, current.Invoices.Single().Total));
    }

    [Fact]
    public async Task PayingARenewalByItsDueDate_KeepsTheDates_ButPayingLaterRestartsTheCycle()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var onTime = await PaidOrganizationAsync(admin, extras: 5);
        var late = await PaidOrganizationAsync(admin, extras: 5);
        foreach (var org in new[] { onTime, late })
            await EndCycleAsync(org, daysAgo: 10);
        await RenewAsync();
        var (_, lateCurrent) = await ReadAsync(late);
        await MoveDueDateAsync(lateCurrent.Invoices.Single().Id, daysAgo: 1);

        var (_, onTimeCurrent) = await ReadAsync(onTime);
        (await PayAsync(admin, onTimeCurrent.Invoices.Single().Id, Today)).EnsureSuccessStatusCode();
        (await PayAsync(admin, lateCurrent.Invoices.Single().Id, Today)).EnsureSuccessStatusCode();

        var (_, paidOnTime) = await ReadAsync(onTime);
        var (_, paidLate) = await ReadAsync(late);
        Assert.Equal((SubscriptionStatus.Active, Today.AddDays(-10)), (paidOnTime.Status, paidOnTime.CurrentPeriodStart));
        Assert.Equal((InvoiceStatus.Paid, Today.AddDays(-10)), (paidOnTime.Invoices.Single().Status, paidOnTime.Invoices.Single().PeriodStart));
        Assert.Equal((SubscriptionStatus.Active, Today), (paidLate.Status, paidLate.CurrentPeriodStart));
        Assert.Equal(BillingPeriod.NextStart(Today, BillingInterval.Monthly), paidLate.CurrentPeriodEnd);
        Assert.Equal(Today, DateOnly.FromDateTime(paidLate.FeatureAdjustments.Single().EffectiveFrom));
    }

    [Fact]
    public async Task AnUnpaidRenewal_GoesPendingThenExpires_LikeAnyUnpaidInvoice()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await EndCycleAsync(org, daysAgo: 0);
        await RenewAsync();
        var (_, renewed) = await ReadAsync(org);
        var invoiceId = renewed.Invoices.Single().Id;

        await MoveDueDateAsync(invoiceId, daysAgo: 1);
        await MoveUnpaidAsync();
        var (_, pending) = await ReadAsync(org);
        Assert.Equal(SubscriptionStatus.Pending, pending.Status);
        Assert.Equal(InvoiceStatus.Overdue, pending.Invoices.Single().Status);

        await MoveDueDateAsync(invoiceId, daysAgo: 34);
        await MoveUnpaidAsync();
        var (_, cancelled) = await ReadAsync(org);
        Assert.Equal((SubscriptionStatus.Cancelled, SubscriptionCancellationReason.NotPaid, false), (cancelled.Status, cancelled.CancellationReason, cancelled.IsCurrent));
        Assert.Equal(InvoiceStatus.Expired, cancelled.Invoices.Single().Status);
    }

    [Fact]
    public async Task TheOrganizationPage_NamesTheRenewalInvoiceThatIsOwed()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await EndCycleAsync(org, daysAgo: 0);
        await RenewAsync();

        var details = await DataAsync(await admin.GetAsync($"/api/admin/organizations/{org.OrganizationId}"));

        Assert.Equal("Renewal", details.GetProperty("nextInvoice").GetProperty("kind").GetString());
        Assert.Equal("Grace", details.GetProperty("subscription").GetProperty("status").GetString());
    }

    private sealed record Org(Guid OrganizationId, Guid PlanId, string OwnerEmail);

    // An organization whose first invoice is paid, so its subscription is Active.
    private async Task<Org> PaidOrganizationAsync(HttpClient admin, int extras = 0)
    {
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        object[] chosen = extras == 0 ? [] : [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = extras }];
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Renewing Co", ownerEmail, chosen));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();

        Guid invoiceId;
        using (var scope = _factory.Services.CreateScope())
            invoiceId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
                .Where(invoice => invoice.TenantId == organizationId).Select(invoice => invoice.Id).SingleAsync();
        (await PayAsync(admin, invoiceId, Today)).EnsureSuccessStatusCode();
        return new Org(organizationId, planId, ownerEmail);
    }

    private static async Task<HttpResponseMessage> PayAsync(HttpClient client, Guid invoiceId, DateOnly paidOn)
    {
        using var form = new MultipartFormDataContent { { new StringContent(paidOn.ToString("yyyy-MM-dd")), "PaymentDate" } };
        return await client.PostAsync($"/api/admin/invoices/{invoiceId}/payments", form);
    }

    // Stands in for time passing: the current cycle ended this many days ago (negative: ends in the future).
    private async Task EndCycleAsync(Org org, int daysAgo)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var end = Today.AddDays(-daysAgo);
        await context.TenantSubscriptions.IgnoreQueryFilters().Where(item => item.TenantId == org.OrganizationId && item.IsCurrent)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.CurrentPeriodStart, end.AddDays(-31)).SetProperty(item => item.CurrentPeriodEnd, end));
    }

    private async Task MoveDueDateAsync(Guid invoiceId, int daysAgo)
    {
        using var scope = _factory.Services.CreateScope();
        var due = Today.AddDays(-daysAgo);
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters().Where(invoice => invoice.Id == invoiceId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(invoice => invoice.DueOn, due).SetProperty(invoice => invoice.OriginalDueOn, due));
    }

    private async Task<int> RenewAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RenewalService>().RenewDueSubscriptions();
    }

    private async Task MoveUnpaidAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices();
    }

    // The organization's earliest subscription and its newest one (the same when it was never renewed).
    private async Task<(TenantSubscription Previous, TenantSubscription Current)> ReadAsync(Org org)
    {
        using var scope = _factory.Services.CreateScope();
        var all = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Include(item => item.Invoices).ThenInclude(invoice => invoice.Lines)
            .Include(item => item.FeatureAdjustments)
            .Where(item => item.TenantId == org.OrganizationId)
            .OrderBy(item => item.StartedAt)
            .ToListAsync();
        return (all.First(), all.Last());
    }
}

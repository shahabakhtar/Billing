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
    public async Task ACycleThatHasEnded_RenewsTheSameSubscription_WithItsHeldExtras_AnEmailedInvoice_AndGrace()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin, extras: 5);
        var before = await ReadAsync(org);
        await EndCycleAsync(org, daysAgo: 0);

        Assert.Equal(1, await RenewAsync());

        var current = await ReadAsync(org);
        Assert.Equal((before.Id, SubscriptionStatus.Grace, true), (current.Id, current.Status, current.IsCurrent));
        Assert.Null(current.EndedAt);
        Assert.Null(current.TrialEndsAt);
        // The dates move only when the renewal is paid.
        Assert.Equal(Today.AddDays(-31), current.CurrentPeriodStart);
        Assert.Equal(Today, current.CurrentPeriodEnd);

        var invoice = RenewalInvoice(current);
        Assert.Equal((InvoiceKind.Renewal, InvoiceStatus.Open), (invoice.Kind, invoice.Status));
        Assert.Equal(Today.AddDays(RenewalTerms.GraceDays), invoice.DueOn);
        Assert.Equal((Today, BillingPeriod.NextStart(Today, BillingInterval.Monthly)), (invoice.PeriodStart, invoice.PeriodEnd));
        Assert.StartsWith($"INV-{DateTime.UtcNow.Year}-", invoice.Number);
        Assert.Equal([InvoiceLineType.Plan, InvoiceLineType.ExtraUnits], invoice.Lines.OrderBy(line => line.SortOrder).Select(line => line.LineType));
        var extraLine = invoice.Lines.Single(line => line.LineType == InvoiceLineType.ExtraUnits);
        // 5 users are one pack of 5.
        Assert.Equal(1, extraLine.Quantity);
        Assert.Equal(invoice.Total, invoice.Lines.Sum(line => line.LineTotal));

        // Last cycle's extras end, and the renewal's work from the first day even though the invoice is unpaid.
        Assert.Equal(1, current.FeatureAdjustments.Count(extra => extra.Status == FeatureAdjustmentStatus.Ended));
        var extra = Assert.Single(current.FeatureAdjustments, item => item.Status == FeatureAdjustmentStatus.Active);
        Assert.Equal((5, invoice.Id), (extra.Quantity, extra.BillingInvoiceId));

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

        Assert.Equal(0, await RenewAsync());

        var current = await ReadAsync(org);
        Assert.Equal(SubscriptionStatus.Active, current.Status);
        Assert.Single(current.Invoices);
    }

    [Fact]
    public async Task APriceChange_IsPickedUpAtRenewal()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        var first = (await ReadAsync(org)).Invoices.Single();
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanPrices
                .Where(price => price.Version.BillingPlanId == org.PlanId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(price => price.Amount, price => price.Amount + 10m));
        }
        await EndCycleAsync(org, daysAgo: 0);

        await RenewAsync();

        var invoice = RenewalInvoice(await ReadAsync(org));
        Assert.Equal(first.Total + 10m, invoice.Total);
    }

    [Fact]
    public async Task RenewingTwiceInARow_StaysOnTheSameSubscription_AndEndsEachCyclesExtras()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin, extras: 5);
        var id = (await ReadAsync(org)).Id;
        await EndCycleAsync(org, daysAgo: 40);
        await RenewAsync();
        (await PayAsync(admin, RenewalInvoice(await ReadAsync(org)).Id, Today)).EnsureSuccessStatusCode();
        await EndCycleAsync(org, daysAgo: 0);

        Assert.Equal(1, await RenewAsync());

        var current = await ReadAsync(org);
        Assert.Equal((id, SubscriptionStatus.Grace), (current.Id, current.Status));
        Assert.Equal(2, current.Invoices.Count(invoice => invoice.Kind == InvoiceKind.Renewal));
        Assert.Equal(2, current.FeatureAdjustments.Count(extra => extra.Status == FeatureAdjustmentStatus.Ended));
        Assert.Single(current.FeatureAdjustments, extra => extra.Status == FeatureAdjustmentStatus.Active);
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

        var current = await ReadAsync(org);
        var line = Assert.Single(RenewalInvoice(current).Lines, line => line.LineType == InvoiceLineType.ExtraUnits);
        Assert.Equal(3, line.Quantity);
        Assert.Contains("you held 5", line.Description);
        Assert.Equal(SubscriptionStatus.Grace, current.Status);
    }

    [Theory]
    [InlineData("no-cash-price", SubscriptionCancellationReason.PlanUnavailable)]
    [InlineData("plan-off", SubscriptionCancellationReason.StoppedByAdmin)]
    [InlineData("organization-off", SubscriptionCancellationReason.StoppedByAdmin)]
    public async Task APlanThatCannotBeRenewed_CancelsAtTheCycleEnd_WithItsReason(string why, SubscriptionCancellationReason reason)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (why == "no-cash-price")
                await context.BillingPlanPrices.Where(price => price.Version.BillingPlanId == org.PlanId).ExecuteUpdateAsync(setters => setters.SetProperty(price => price.IsActive, false));
            else if (why == "plan-off")
                await context.BillingPlans.Where(plan => plan.Id == org.PlanId).ExecuteUpdateAsync(setters => setters.SetProperty(plan => plan.IsActive, false));
            else
                await context.Organizations.Where(item => item.Id == org.OrganizationId).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsActive, false));
        }
        await EndCycleAsync(org, daysAgo: 0);

        await RenewAsync();

        var subscription = await ReadAsync(org);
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

        var current = await ReadAsync(org);
        var invoice = RenewalInvoice(current);
        Assert.Equal(SubscriptionStatus.Active, current.Status);
        Assert.Equal((InvoiceStatus.Paid, 0m), (invoice.Status, invoice.Total));
        Assert.Equal((invoice.PeriodStart, invoice.PeriodEnd), (current.CurrentPeriodStart, current.CurrentPeriodEnd));
    }

    [Fact]
    public async Task PayingARenewalByItsDueDate_MovesTheSubscriptionToTheInvoicesCycle()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin, extras: 5);
        await EndCycleAsync(org, daysAgo: 3);
        await RenewAsync();
        var invoice = RenewalInvoice(await ReadAsync(org));

        (await PayAsync(admin, invoice.Id, Today)).EnsureSuccessStatusCode();

        var paid = await ReadAsync(org);
        Assert.Equal(SubscriptionStatus.Active, paid.Status);
        Assert.Equal((Today.AddDays(-3), BillingPeriod.NextStart(Today.AddDays(-3), BillingInterval.Monthly)), (paid.CurrentPeriodStart, paid.CurrentPeriodEnd));
        Assert.Equal(InvoiceStatus.Paid, RenewalInvoice(paid).Status);
        Assert.Equal(Today.AddDays(-3), RenewalInvoice(paid).PeriodStart);
    }

    [Fact]
    public async Task PayingARenewalAfterItsDueDate_IsRejected()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await EndCycleAsync(org, daysAgo: 0);
        await RenewAsync();
        var invoice = RenewalInvoice(await ReadAsync(org));
        await MoveDueDateAsync(invoice.Id, daysAgo: 1);

        using var response = await PayAsync(admin, invoice.Id, Today);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(InvoiceStatus.Open, RenewalInvoice(await ReadAsync(org)).Status);
    }

    [Fact]
    public async Task AnUnpaidRenewal_ExpiresTheDayAfterItsDueDate_AndCancelsTheSubscription()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var org = await PaidOrganizationAsync(admin);
        await EndCycleAsync(org, daysAgo: 0);
        await RenewAsync();
        var invoiceId = RenewalInvoice(await ReadAsync(org)).Id;

        await MoveDueDateAsync(invoiceId, daysAgo: 0);
        await MoveUnpaidAsync();
        Assert.Equal(SubscriptionStatus.Grace, (await ReadAsync(org)).Status);

        await MoveDueDateAsync(invoiceId, daysAgo: 1);
        await MoveUnpaidAsync();

        var cancelled = await ReadAsync(org);
        Assert.Equal((SubscriptionStatus.Cancelled, SubscriptionCancellationReason.NotPaid, false), (cancelled.Status, cancelled.CancellationReason, cancelled.IsCurrent));
        Assert.Equal(InvoiceStatus.Expired, RenewalInvoice(cancelled).Status);
        Assert.All(cancelled.FeatureAdjustments, extra => Assert.NotEqual(FeatureAdjustmentStatus.Active, extra.Status));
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

    private static BillingInvoice RenewalInvoice(TenantSubscription subscription) =>
        subscription.Invoices.Where(invoice => invoice.Kind == InvoiceKind.Renewal).OrderByDescending(invoice => invoice.IssuedAt).First();

    private async Task<TenantSubscription> ReadAsync(Org org)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Include(item => item.Invoices).ThenInclude(invoice => invoice.Lines)
            .Include(item => item.FeatureAdjustments)
            .SingleAsync(item => item.TenantId == org.OrganizationId);
    }
}

using System.Net;
using System.Net.Http.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Entities.Emails;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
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

        using var response = await ChooseAsync(admin, organizationId, restartPlanId, "Customer requested it");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal("Pending", data.GetProperty("subscriptionStatus").GetString());
        Assert.True(data.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("First", data.GetProperty("invoiceKind").GetString());
        Assert.Equal(Today.AddDays(7), DateOnly.Parse(data.GetProperty("dueOn").GetString()!));

        var current = await ReadCurrentAsync(organizationId);
        Assert.Equal(SubscriptionStatus.Pending, current.Status);
        Assert.Null(current.TrialEndsAt);
        using var scope = _factory.Services.CreateScope();
        var allForTenant = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(item => item.TenantId == organizationId);
        Assert.Equal(2, allForTenant);
    }

    [Fact]
    public async Task WithNoReason_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var trialPlanId = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var organizationId = await CreateAndCancelAsync(admin, trialPlanId);
        var restartPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, organizationId, restartPlanId, "");

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Restart_RecordsAnAuditRow_WithNoFromSubscription()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var trialPlanId = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var organizationId = await CreateAndCancelAsync(admin, trialPlanId);
        var restartPlanId = await PublishedPlanAsync(_factory, admin);

        var data = await DataAsync(await ChooseAsync(admin, organizationId, restartPlanId, "Customer paid again"));

        var change = await ReadChangeAsync(organizationId);
        Assert.Null(change.FromSubscriptionId);
        Assert.Equal(data.GetProperty("subscriptionId").GetGuid(), change.ToSubscriptionId);
        Assert.Equal(data.GetProperty("invoiceId").GetGuid(), change.BillingInvoiceId);
        Assert.True(change.ChangedByAdmin);
        Assert.NotNull(change.ChangedBy);
        Assert.Equal("Customer paid again", change.Reason);
        Assert.Equal(0, change.CreditAmount);
    }

    [Fact]
    public async Task WhilePending_ChoosingAPlan_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var firstPlanId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, firstPlanId);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Customer requested it");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(ChoosePlanService.PendingMessage, await response.Content.ReadAsStringAsync());
        var unchanged = await ReadCurrentAsync(created.OrganizationId);
        Assert.Equal(created.SubscriptionId, unchanged.Id);
        Assert.Equal(SubscriptionStatus.Pending, unchanged.Status);
    }

    [Fact]
    public async Task AfterCancellingThePendingSubscription_ChoosingAPlan_RunsAsARestart()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var firstPlanId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, firstPlanId);
        (await admin.PostAsJsonAsync($"/api/admin/invoices/{created.InvoiceId}/cancel",
            new { reason = "Wants a different plan", choice = "CancelSubscription" })).EnsureSuccessStatusCode();
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal("Pending", data.GetProperty("subscriptionStatus").GetString());
        Assert.True(data.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("First", data.GetProperty("invoiceKind").GetString());
    }

    [Fact]
    public async Task ChoosingAPlan_ForAnActiveSubscription_CancelsTheOldSubscriptionAtOnce()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a bigger plan");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.True(data.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("PlanChange", data.GetProperty("invoiceKind").GetString());

        var old = await ReadSubscriptionAsync(created.SubscriptionId);
        Assert.False(old.IsCurrent);
        Assert.Equal(SubscriptionStatus.Cancelled, old.Status);
        Assert.Equal(SubscriptionCancellationReason.PlanChanged, old.CancellationReason);
        // Already paid, so cancelling the subscription doesn't rewrite it.
        var oldInvoice = await ReadInvoiceAsync(created.InvoiceId);
        Assert.Equal(InvoiceStatus.Paid, oldInvoice.Status);

        var current = await ReadCurrentAsync(created.OrganizationId);
        Assert.Equal(data.GetProperty("subscriptionId").GetGuid(), current.Id);
    }

    [Fact]
    public async Task ChoosingAPlan_ForAnActiveSubscription_WithFullCredit_IsPaidAndActiveAtOnce()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        // Same day, same price (both test plans are 5000/month): the credit equals the new invoice exactly.
        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan");

        var data = await DataAsync(response);
        Assert.Equal(0, data.GetProperty("invoiceTotal").GetDecimal());
        Assert.Equal("Paid", data.GetProperty("invoiceStatus").GetString());
        Assert.Equal("Active", data.GetProperty("subscriptionStatus").GetString());

        var change = await ReadChangeAsync(created.OrganizationId);
        Assert.Equal(5000, change.CreditAmount);
        var current = await ReadCurrentAsync(created.OrganizationId);
        Assert.Equal(SubscriptionStatus.Active, current.Status);
        Assert.Equal(Today, current.CurrentPeriodStart);
    }

    [Fact]
    public async Task ChoosingAPlan_ForAnActiveSubscription_WithPartialCredit_DiscountsTheInvoice_AndStaysOpen()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        var (periodStart, periodEnd) = await ShiftPeriodBackAsync(created.OrganizationId, daysElapsed: 10);
        var expectedCredit = PlanChangeCredit.For(SubscriptionStatus.Active, Today, 5000m, periodStart, periodEnd);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan");

        var data = await DataAsync(response);
        Assert.True(expectedCredit is > 0 and < 5000, $"Expected a partial credit, got {expectedCredit}.");
        Assert.Equal(5000m - expectedCredit, data.GetProperty("invoiceTotal").GetDecimal());
        Assert.Equal("Open", data.GetProperty("invoiceStatus").GetString());
        Assert.Equal("Pending", data.GetProperty("subscriptionStatus").GetString());
        Assert.Equal(Today.AddDays(7), DateOnly.Parse(data.GetProperty("dueOn").GetString()!));

        var change = await ReadChangeAsync(created.OrganizationId);
        Assert.Equal(expectedCredit, change.CreditAmount);
    }

    [Fact]
    public async Task ChoosingAPlan_ForAnActiveSubscription_CreditsAnExtraOnItsOwnEffectivePeriod_NotThePlansPeriod()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin,
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);
        var (periodStart, periodEnd) = await ShiftPeriodBackAsync(created.OrganizationId, daysElapsed: 10);
        // Stands in for an extra bought mid-period (T44), paying only for a shorter, differently-placed window
        // than the plan's own period: it must be prorated on its own dates, not the plan's.
        var extraFrom = Today.AddDays(-20);
        var extraTo = Today.AddDays(10);
        await ShiftExtraWindowAsync(created.SubscriptionId, extraFrom, extraTo);
        var expectedCredit = PlanChangeCredit.For(
            SubscriptionStatus.Active, Today, 5000m, periodStart, periodEnd, [(300m, extraFrom, extraTo)]);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan");

        var data = await DataAsync(response);
        Assert.Equal(5000m - expectedCredit, data.GetProperty("invoiceTotal").GetDecimal());
        var change = await ReadChangeAsync(created.OrganizationId);
        Assert.Equal(expectedCredit, change.CreditAmount);
    }

    [Fact]
    public async Task ChoosingAPlanAgain_RightAfterANowPaidPlanChange_CreditsOnlyWhatWasActuallyPaid()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        var (periodStart, periodEnd) = await ShiftPeriodBackAsync(created.OrganizationId, daysElapsed: 10);
        var firstCredit = PlanChangeCredit.For(SubscriptionStatus.Active, Today, 5000m, periodStart, periodEnd);
        Assert.True(firstCredit is > 0 and < 5000, $"Expected a partial credit, got {firstCredit}.");
        var planBId = await PublishedPlanAsync(_factory, admin);

        // Changing to plan B, with a new extra: discounted only by the old plan's unused days (firstCredit).
        var firstChange = await DataAsync(await ChooseAsync(admin, created.OrganizationId, planBId, "Wants a bigger plan",
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]));
        var invoiceTotal = firstChange.GetProperty("invoiceTotal").GetDecimal();
        Assert.Equal(5000m + 300m - firstCredit, invoiceTotal);
        Assert.True(invoiceTotal < 5300m, $"Expected a discount, got {invoiceTotal}.");
        var invoiceId = firstChange.GetProperty("invoiceId").GetGuid();

        // Paid in full the same day: plan B's subscription becomes Active, with its whole period still unused.
        using (var form = new MultipartFormDataContent { { new StringContent(Today.ToString("yyyy-MM-dd")), "PaymentDate" } })
            (await admin.PostAsync($"/api/admin/invoices/{invoiceId}/payments", form)).EnsureSuccessStatusCode();

        // Changing plan again, the same day: the credit must equal what was actually paid for plan B and its
        // extra (invoiceTotal), never their undiscounted price (5300) — the bug this guards against.
        var planCId = await PublishedPlanAsync(_factory, admin);
        var secondChange = await DataAsync(await ChooseAsync(admin, created.OrganizationId, planCId, "Wants a different plan again"));

        using var scope = _factory.Services.CreateScope();
        var change = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptionChanges.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.ToSubscriptionId == secondChange.GetProperty("subscriptionId").GetGuid());
        Assert.Equal(invoiceTotal, change.CreditAmount);
        Assert.Equal(5000m - invoiceTotal, secondChange.GetProperty("invoiceTotal").GetDecimal());
    }

    [Fact]
    public async Task ChoosingAPlan_ForATrialingSubscription_CancelsItAtOnce_WithNoCredit()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var trialPlanId = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var created = await CreateAsync(admin, trialPlanId);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan");

        var data = await DataAsync(response);
        Assert.Equal(5000, data.GetProperty("invoiceTotal").GetDecimal());
        var old = await ReadSubscriptionAsync(created.SubscriptionId);
        Assert.Equal(SubscriptionStatus.Cancelled, old.Status);
        Assert.Equal(SubscriptionCancellationReason.PlanChanged, old.CancellationReason);
        var change = await ReadChangeAsync(created.OrganizationId);
        Assert.Equal(0, change.CreditAmount);
    }

    [Fact]
    public async Task ChoosingAPlan_ForAGraceSubscription_CancelsItAtOnce_WithNoCredit_AndCancelsItsRenewalInvoice()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        await PushIntoGraceAsync(created.OrganizationId);
        var renewalInvoiceId = await UnpaidInvoiceIdAsync(created.SubscriptionId);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        using var response = await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan");

        var data = await DataAsync(response);
        Assert.Equal(5000, data.GetProperty("invoiceTotal").GetDecimal());
        var old = await ReadSubscriptionAsync(created.SubscriptionId);
        Assert.Equal(SubscriptionStatus.Cancelled, old.Status);
        var renewalInvoice = await ReadInvoiceAsync(renewalInvoiceId);
        Assert.Equal(InvoiceStatus.Cancelled, renewalInvoice.Status);
        var change = await ReadChangeAsync(created.OrganizationId);
        Assert.Equal(0, change.CreditAmount);
    }

    [Fact]
    public async Task ChangingPlan_RecordsAnAuditRow_WithTheOldSubscriptionAsFrom()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);

        await DataAsync(await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a bigger plan"));

        var change = await ReadChangeAsync(created.OrganizationId);
        Assert.Equal(created.SubscriptionId, change.FromSubscriptionId);
        Assert.Equal("Wants a bigger plan", change.Reason);
    }

    [Fact]
    public async Task TheDayAfterItsDueDate_AnUnpaidPlanChangeInvoiceExpires_AndItsSubscriptionIsCancelled()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        // Leaves only a partial credit, so the new invoice is not paid off on the spot.
        await ShiftPeriodBackAsync(created.OrganizationId, daysElapsed: 10);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);
        var choose = await DataAsync(await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan"));
        var newSubscriptionId = choose.GetProperty("subscriptionId").GetGuid();
        var newInvoiceId = choose.GetProperty("invoiceId").GetGuid();
        Assert.Equal("Open", choose.GetProperty("invoiceStatus").GetString());

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.Id == newInvoiceId);
            invoice.DueOn = Today.AddDays(-1);
            invoice.OriginalDueOn = invoice.DueOn;
            await context.SaveChangesAsync();
        }

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices();

        var newSubscription = await ReadSubscriptionAsync(newSubscriptionId);
        Assert.Equal(SubscriptionStatus.Cancelled, newSubscription.Status);
        Assert.Equal(SubscriptionCancellationReason.NotPaid, newSubscription.CancellationReason);
        var oldSubscription = await ReadSubscriptionAsync(created.SubscriptionId);
        Assert.False(oldSubscription.IsCurrent);
        Assert.Equal(SubscriptionStatus.Cancelled, oldSubscription.Status);
    }

    [Fact]
    public async Task PreviewUnusedAmount_ForACancelledOrganization_IsEmpty()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var trialPlanId = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var organizationId = await CreateAndCancelAsync(admin, trialPlanId);

        var preview = await DataAsync(await PreviewAsync(admin, organizationId));

        Assert.Equal(0, preview.GetProperty("total").GetDecimal());
        Assert.Empty(preview.GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task PreviewUnusedAmount_WhilePending_IsEmpty()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, planId);

        var preview = await DataAsync(await PreviewAsync(admin, created.OrganizationId));

        Assert.Equal(0, preview.GetProperty("total").GetDecimal());
        Assert.Empty(preview.GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task PreviewUnusedAmount_ForATrialingSubscription_IsEmpty()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var trialPlanId = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var created = await CreateAsync(admin, trialPlanId);

        var preview = await DataAsync(await PreviewAsync(admin, created.OrganizationId));

        Assert.Equal(0, preview.GetProperty("total").GetDecimal());
        Assert.Empty(preview.GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task PreviewUnusedAmount_ForAGraceSubscription_IsEmpty()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        await PushIntoGraceAsync(created.OrganizationId);

        var preview = await DataAsync(await PreviewAsync(admin, created.OrganizationId));

        Assert.Equal(0, preview.GetProperty("total").GetDecimal());
        Assert.Empty(preview.GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task PreviewUnusedAmount_ForAnActiveSubscription_MatchesWhatChoosingAPlanWouldDiscount()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        await ShiftPeriodBackAsync(created.OrganizationId, daysElapsed: 10);

        var preview = await DataAsync(await PreviewAsync(admin, created.OrganizationId));

        var lines = preview.GetProperty("lines").EnumerateArray().ToList();
        var line = Assert.Single(lines);
        var firstInvoice = await ReadInvoiceAsync(created.InvoiceId);
        Assert.Equal(firstInvoice.Number, line.GetProperty("invoiceNumber").GetString());
        Assert.Equal("First", line.GetProperty("invoiceKind").GetString());
        var previewTotal = preview.GetProperty("total").GetDecimal();
        Assert.True(previewTotal is > 0 and < 5000, $"Expected a partial credit, got {previewTotal}.");

        var otherPlanId = await PublishedPlanAsync(_factory, admin);
        var choose = await DataAsync(await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan"));

        Assert.Equal(5000m - previewTotal, choose.GetProperty("invoiceTotal").GetDecimal());
        var change = await ReadChangeAsync(created.OrganizationId);
        Assert.Equal(previewTotal, change.CreditAmount);
    }

    [Fact]
    public async Task PreviewUnusedAmount_ForAnActiveSubscription_WithAnExtraOnItsOwnWindow_NamesEachLinesInvoice()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin,
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);
        await ShiftPeriodBackAsync(created.OrganizationId, daysElapsed: 10);
        // Stands in for an extra bought mid-period (T44): its own window, not the plan's.
        var extraFrom = Today.AddDays(-20);
        var extraTo = Today.AddDays(10);
        await ShiftExtraWindowAsync(created.SubscriptionId, extraFrom, extraTo);

        var preview = await DataAsync(await PreviewAsync(admin, created.OrganizationId));

        var lines = preview.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(2, lines.Count);
        var firstInvoice = await ReadInvoiceAsync(created.InvoiceId);
        Assert.All(lines, line => Assert.Equal(firstInvoice.Number, line.GetProperty("invoiceNumber").GetString()));
        var extraLine = lines.Single(line => line.GetProperty("description").GetString()!.Contains("extra"));
        Assert.Equal(extraFrom, DateOnly.Parse(extraLine.GetProperty("periodStart").GetString()!));
        Assert.Equal(BillingPeriod.LastDay(extraTo), DateOnly.Parse(extraLine.GetProperty("periodLastDay").GetString()!));
        var previewTotal = preview.GetProperty("total").GetDecimal();

        var otherPlanId = await PublishedPlanAsync(_factory, admin);
        var choose = await DataAsync(await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan"));

        Assert.Equal(5000m - previewTotal, choose.GetProperty("invoiceTotal").GetDecimal());
    }

    [Fact]
    public async Task ChangingPlan_WithNothingToPay_EmailsTheOwner_WithTheInvoice()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);

        var data = await DataAsync(await ChooseAsync(admin, created.OrganizationId, await PublishedPlanAsync(_factory, admin), "Private reason"));

        var email = await ReadEmailAsync(data.GetProperty("invoiceId").GetGuid());
        Assert.Equal("Your plan for Choose Plan Co has changed", email.Subject);
        Assert.Contains("There is nothing to pay", email.HtmlBody);
        Assert.DoesNotContain("Private reason", email.HtmlBody);
    }

    [Theory]
    [InlineData(false, "bank transfer or in cash")]
    [InlineData(true, "/pay/")]
    public async Task ChangingPlan_WithAnAmountToPay_EmailsHowToPay(bool isPaidOnline, string expected)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);
        await ShiftPeriodBackAsync(created.OrganizationId, daysElapsed: 10);
        var otherPlanId = await PublishedPlanAsync(_factory, admin);
        if (isPaidOnline)
            await AddPolarPriceAsync(otherPlanId, 6000m);

        var data = await DataAsync(await ChooseAsync(admin, created.OrganizationId, otherPlanId, "Wants a different plan"));

        var email = await ReadEmailAsync(data.GetProperty("invoiceId").GetGuid());
        Assert.Contains(expected, email.HtmlBody);
        Assert.Contains("Discount for unused days", email.HtmlBody);
    }

    [Fact]
    public async Task Restarting_EmailsTheOwner()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var organizationId = await CreateAndCancelAsync(admin, await PublishedPlanAsync(_factory, admin));

        var data = await DataAsync(await ChooseAsync(admin, organizationId, await PublishedPlanAsync(_factory, admin), "Paid again"));

        Assert.Equal("Your subscription for Choose Plan Co has restarted", (await ReadEmailAsync(data.GetProperty("invoiceId").GetGuid())).Subject);
    }

    [Fact]
    public async Task ChangingPlan_EmailsTheBillingTeam_WhatChangedAndWhy()
    {
        var teamEmail = await SetCompanyEmailAsync($"team-{Guid.NewGuid():N}@billing.test");
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);

        var data = await DataAsync(await ChooseAsync(admin, created.OrganizationId, await PublishedPlanAsync(_factory, admin), "Wants a bigger plan"));

        var email = Assert.Single(await ReadEmailsToAsync(teamEmail));
        Assert.Equal("Choose Plan Co changed plan", email.Subject);
        Assert.Contains("Wants a bigger plan", email.HtmlBody);
        Assert.Contains(data.GetProperty("invoiceNumber").GetString()!, email.HtmlBody);
        Assert.Contains("Cash", email.HtmlBody);
        Assert.Contains($"/admin/organizations/{created.OrganizationId}", email.HtmlBody);
        Assert.Null(email.AttachedInvoiceId);
    }

    [Fact]
    public async Task Restarting_EmailsTheBillingTeam()
    {
        var teamEmail = await SetCompanyEmailAsync($"team-{Guid.NewGuid():N}@billing.test");
        var admin = await _factory.CreateSystemAdminClientAsync();
        var organizationId = await CreateAndCancelAsync(admin, await PublishedPlanAsync(_factory, admin));

        await DataAsync(await ChooseAsync(admin, organizationId, await PublishedPlanAsync(_factory, admin), "Paid again"));

        Assert.Equal("Choose Plan Co restarted its subscription", Assert.Single(await ReadEmailsToAsync(teamEmail)).Subject);
    }

    [Fact]
    public async Task WithNoCompanyEmail_TheBillingTeamIsNotEmailed()
    {
        await SetCompanyEmailAsync(string.Empty);
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await PaidOrganizationAsync(admin);

        var data = await DataAsync(await ChooseAsync(admin, created.OrganizationId, await PublishedPlanAsync(_factory, admin), "Wants a bigger plan"));

        Assert.Equal("Your plan for Choose Plan Co has changed", (await ReadEmailAsync(data.GetProperty("invoiceId").GetGuid())).Subject);
        Assert.Empty(await ReadEmailsToAsync(string.Empty));
    }

    // The company profile is one shared row: the team address is the email on it.
    private async Task<string> SetCompanyEmailAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var profile = await context.CompanyProfiles.OrderBy(item => item.Id).FirstOrDefaultAsync();
        if (profile == null)
            context.CompanyProfiles.Add(new CompanyProfile { Id = Guid.NewGuid(), Name = "Our company", Email = email });
        else
            profile.Email = email;
        await context.SaveChangesAsync();
        return email;
    }

    private async Task<List<EmailOutboxMessage>> ReadEmailsToAsync(string toEmail)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.AsNoTracking()
            .Where(email => email.ToEmail == toEmail).ToListAsync();
    }

    // Single: the customer must get exactly one email about the new invoice.
    private async Task<EmailOutboxMessage> ReadEmailAsync(Guid invoiceId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.AsNoTracking().SingleAsync(email => email.AttachedInvoiceId == invoiceId);
    }

    private async Task AddPolarPriceAsync(Guid planId, decimal amount)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.BillingPlanPrices.Add(new BillingPlanPrice
        {
            Id = Guid.NewGuid(),
            BillingPlanVersionId = await context.BillingPlanVersions.Where(version => version.BillingPlanId == planId).Select(version => version.Id).SingleAsync(),
            BillingRegionId = await context.BillingRegions.Where(region => region.IsDefault).Select(region => region.Id).SingleAsync(),
            BillingGatewayId = await context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Polar).Select(gateway => gateway.Id).SingleAsync(),
            Currency = Currency.PKR,
            Amount = amount,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> PreviewAsync(HttpClient admin, Guid organizationId)
        => admin.GetAsync($"/api/admin/organizations/{organizationId}/choose-plan/unused-amount");

    private sealed record Created(Guid OrganizationId, Guid SubscriptionId, Guid InvoiceId);

    private async Task<Created> CreateAsync(HttpClient admin, Guid planId, object[]? extras = null)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Choose Plan Co", NewEmail(), extras));
        var data = await DataAsync(response);
        var organizationId = data.GetProperty("id").GetGuid();
        var subscriptionId = data.GetProperty("subscriptionId").GetGuid();
        var invoiceId = data.GetProperty("invoiceId").GetGuid();
        return new Created(organizationId, subscriptionId, invoiceId);
    }

    // An organization whose first invoice is paid today, so its subscription is Active with CurrentPeriodStart == Today.
    private async Task<Created> PaidOrganizationAsync(HttpClient admin, object[]? extras = null)
    {
        var planId = await PublishedPlanAsync(_factory, admin);
        var created = await CreateAsync(admin, planId, extras);
        using var form = new MultipartFormDataContent { { new StringContent(Today.ToString("yyyy-MM-dd")), "PaymentDate" } };
        (await admin.PostAsync($"/api/admin/invoices/{created.InvoiceId}/payments", form)).EnsureSuccessStatusCode();
        return created;
    }

    // Stands in for an extra bought for a shorter or differently-placed window than the plan's own period (T44).
    private async Task ShiftExtraWindowAsync(Guid subscriptionId, DateOnly effectiveFrom, DateOnly effectiveTo)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.TenantFeatureAdjustments.IgnoreQueryFilters().Where(item => item.TenantSubscriptionId == subscriptionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.EffectiveFrom, effectiveFrom.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))
                .SetProperty(item => item.EffectiveTo, (DateTime?)effectiveTo.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)));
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

    private static Task<HttpResponseMessage> ChooseAsync(HttpClient admin, Guid organizationId, Guid planId, string reason, object[]? extras = null)
        => admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/choose-plan",
            new { planId, extras = extras ?? Array.Empty<object>(), reason });

    // Stands in for time passing within the current period: shifts its start and end back by the same amount,
    // so "today" lands this many days into it, without changing how long the period is.
    private async Task<(DateOnly PeriodStart, DateOnly PeriodEnd)> ShiftPeriodBackAsync(Guid organizationId, int daysElapsed)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters()
            .SingleAsync(item => item.TenantId == organizationId && item.IsCurrent);
        subscription.CurrentPeriodStart = subscription.CurrentPeriodStart.AddDays(-daysElapsed);
        subscription.CurrentPeriodEnd = subscription.CurrentPeriodEnd.AddDays(-daysElapsed);
        await context.SaveChangesAsync();
        return (subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd);
    }

    // Stands in for time passing: the current cycle ends today, then the renewal job issues the renewal invoice,
    // moving the subscription into Grace.
    private async Task PushIntoGraceAsync(Guid organizationId)
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.TenantSubscriptions.IgnoreQueryFilters().Where(item => item.TenantId == organizationId && item.IsCurrent)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.CurrentPeriodStart, Today.AddDays(-31))
                    .SetProperty(item => item.CurrentPeriodEnd, Today));
        }
        using var renew = _factory.Services.CreateScope();
        await renew.ServiceProvider.GetRequiredService<RenewalService>().RenewDueSubscriptions();
    }

    private async Task<TenantSubscription> ReadCurrentAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.TenantId == organizationId && item.IsCurrent);
    }

    private async Task<TenantSubscription> ReadSubscriptionAsync(Guid subscriptionId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.Id == subscriptionId);
    }

    private async Task<BillingInvoice> ReadInvoiceAsync(Guid invoiceId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.Id == invoiceId);
    }

    private async Task<Guid> UnpaidInvoiceIdAsync(Guid subscriptionId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.TenantSubscriptionId == subscriptionId && item.Status == InvoiceStatus.Open)
            .Select(item => item.Id).SingleAsync();
    }

    private async Task<TenantSubscriptionChange> ReadChangeAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptionChanges.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.TenantId == organizationId);
    }
}

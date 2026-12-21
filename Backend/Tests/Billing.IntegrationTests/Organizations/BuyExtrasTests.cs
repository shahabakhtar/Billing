using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Abstractions;
using Billing.Application.Helpers;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;
using static Billing.IntegrationTests.Subscriptions.SuitesUsageRenewalTests;

namespace Billing.IntegrationTests.Organizations;

// An Active subscription on the Suites plan (10 users, up to 5 more in one pack at PKR 300 a month) with 7 of its
// 31 days left: one extra user costs 300 × 7 / 31 = 67.74, rounded to PKR 68.
[Collection(ApiCollection.Name)]
public class BuyExtrasTests
{
    private readonly BillingApiFactory _factory;

    public BuyExtrasTests(BillingApiFactory factory)
    {
        _factory = factory;
        _factory.Polar.HasSavedCard = false;
        _factory.Polar.ChargeResult = new PolarChargeResult(true, false, false, null);
        _factory.Polar.ThrowOnCharge = false;
        _factory.Polar.ChargedInvoiceIds.Clear();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task TheOptions_ShowEachExtraForTheDaysLeft_WithItsUsage()
    {
        var organizationId = await ActiveOrganizationAsync();
        _factory.Suites.Usage[organizationId.ToString()] = new Dictionary<string, int> { ["users"] = 12, ["projects"] = 1, ["boards"] = 0 };
        var admin = await _factory.CreateSystemAdminClientAsync();

        var options = await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}/extras"));

        Assert.False(options.TryGetProperty("blockedMessage", out _));
        Assert.Equal((7, 31), (options.GetProperty("daysLeft").GetInt32(), options.GetProperty("periodDays").GetInt32()));
        var users = Assert.Single(options.GetProperty("features").EnumerateArray());
        Assert.Equal(ApplicationFeatures.SuitesUsersId, users.GetProperty("applicationFeatureId").GetGuid());
        Assert.Equal((10, 0, 5, 5), (users.GetProperty("included").GetInt32(), users.GetProperty("held").GetInt32(),
            users.GetProperty("moreAllowed").GetInt32(), users.GetProperty("step").GetInt32()));
        Assert.Equal((300m, 68m), (users.GetProperty("fullPackAmount").GetDecimal(), users.GetProperty("packAmount").GetDecimal()));
        Assert.Equal(12, users.GetProperty("usage").GetInt32());
    }

    [Fact]
    public async Task Buying_IssuesAnExtrasInvoiceDueTomorrow_AndEmailsTheOwner_WithoutTouchingThePeriod()
    {
        var organizationId = await ActiveOrganizationAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();

        var result = await DataAsync(await BuyAsync(admin, organizationId, 5));

        var subscription = await ReadAsync(organizationId);
        var invoice = ExtrasInvoice(subscription);
        Assert.Equal(invoice.Id, result.GetProperty("invoiceId").GetGuid());
        Assert.Equal((InvoiceStatus.Open, 68m, Today.AddDays(1)), (invoice.Status, invoice.Total, invoice.DueOn));
        var line = Assert.Single(invoice.Lines);
        Assert.Equal((1, 68m), (line.Quantity, line.UnitAmount));
        var extra = Assert.Single(subscription.FeatureAdjustments);
        Assert.Equal((FeatureAdjustmentStatus.PendingPayment, 7, 31), (extra.Status, extra.RemainingDays, extra.PeriodDays));
        Assert.Equal((SubscriptionStatus.Active, Today.AddDays(-24), Today.AddDays(7)),
            (subscription.Status, subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd));
        Assert.Equal("Your invoice for extras on Suites Co", (await ReadEmailAsync(invoice.Id)).Subject);
    }

    [Fact]
    public async Task OnlyAnActiveSubscription_CanBuy()
    {
        var organizationId = await ActiveOrganizationAsync();
        await UpdateSubscriptionAsync(organizationId, status: SubscriptionStatus.Grace);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await BuyAsync(admin, organizationId, 5);
        var options = await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}/extras"));

        await AssertRefusedAsync(response, ExtrasPurchaseService.NotActiveMessage);
        Assert.Equal(ExtrasPurchaseService.NotActiveMessage, options.GetProperty("blockedMessage").GetString());
        Assert.DoesNotContain((await ReadAsync(organizationId)).Invoices, invoice => invoice.Kind == InvoiceKind.Extras);
    }

    [Fact]
    public async Task ASecondPurchase_WhileOneIsWaitingToBePaid_IsRefused()
    {
        var organizationId = await ActiveOrganizationAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();
        (await BuyAsync(admin, organizationId, 5)).EnsureSuccessStatusCode();

        using var second = await BuyAsync(admin, organizationId, 5);

        await AssertRefusedAsync(second, ExtrasPurchaseService.OpenInvoiceMessage);
        Assert.Single((await ReadAsync(organizationId)).Invoices, invoice => invoice.Kind == InvoiceKind.Extras);
    }

    [Fact]
    public async Task WithNoDaysLeft_NothingCanBeBought()
    {
        var organizationId = await ActiveOrganizationAsync();
        await UpdateSubscriptionAsync(organizationId, periodEnd: Today);
        var admin = await _factory.CreateSystemAdminClientAsync();

        await AssertRefusedAsync(await BuyAsync(admin, organizationId, 5), ExtrasPurchase.NoDaysLeftMessage);
    }

    [Fact]
    public async Task Paying_StartsTheExtrasOnThePaymentDate_AndKeepsTheDaysTheyWerePricedFor()
    {
        var organizationId = await ActiveOrganizationAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();
        var invoiceId = (await DataAsync(await BuyAsync(admin, organizationId, 5))).GetProperty("invoiceId").GetGuid();
        await MoveIssueDateBackAsync(invoiceId);

        (await PayAsync(admin, invoiceId, Today)).EnsureSuccessStatusCode();

        var subscription = await ReadAsync(organizationId);
        Assert.Equal(InvoiceStatus.Paid, ExtrasInvoice(subscription).Status);
        var extra = Assert.Single(subscription.FeatureAdjustments);
        Assert.Equal(FeatureAdjustmentStatus.Active, extra.Status);
        Assert.Equal((Today, Today.AddDays(7)), (DateOnly.FromDateTime(extra.EffectiveFrom), DateOnly.FromDateTime(extra.EffectiveTo!.Value)));
        Assert.Equal((7, 31), (extra.RemainingDays, extra.PeriodDays));
        Assert.Equal((SubscriptionStatus.Active, Today.AddDays(-24), Today.AddDays(7)),
            (subscription.Status, subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd));
    }

    [Fact]
    public async Task Unpaid_ItExpiresTheDayAfterItsDueDate_AndTheSubscriptionCarriesOn()
    {
        var organizationId = await ActiveOrganizationAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();
        var invoiceId = (await DataAsync(await BuyAsync(admin, organizationId, 5))).GetProperty("invoiceId").GetGuid();
        await MoveIssueDateBackAsync(invoiceId, days: 2);

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices();

        var subscription = await ReadAsync(organizationId);
        var invoice = ExtrasInvoice(subscription);
        Assert.Equal((InvoiceStatus.Expired, "Not paid on time"), (invoice.Status, invoice.StatusReason));
        Assert.Equal(FeatureAdjustmentStatus.Cancelled, Assert.Single(subscription.FeatureAdjustments).Status);
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);
        Assert.True(subscription.IsCurrent);
    }

    [Fact]
    public async Task TheRenewal_CancelsAnUnpaidExtrasInvoice_WithAReason()
    {
        var organizationId = await ActiveOrganizationAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();
        (await BuyAsync(admin, organizationId, 5)).EnsureSuccessStatusCode();
        await UpdateSubscriptionAsync(organizationId, periodEnd: Today);
        _factory.Suites.Usage[organizationId.ToString()] = new Dictionary<string, int> { ["users"] = 10, ["projects"] = 3, ["boards"] = 0 };

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<RenewalService>().RenewDueSubscriptions();

        var subscription = await ReadAsync(organizationId);
        var invoice = ExtrasInvoice(subscription);
        Assert.Equal((InvoiceStatus.Cancelled, RenewalService.ExtrasPeriodEndedReason), (invoice.Status, invoice.StatusReason));
        Assert.DoesNotContain(subscription.FeatureAdjustments, extra => extra.Status == FeatureAdjustmentStatus.PendingPayment);
        Assert.Single(subscription.Invoices, item => item.Kind == InvoiceKind.Renewal);
    }

    [Fact]
    public async Task AnAdmin_CancelsItWithAReasonOnly_AndTheSubscriptionCarriesOn()
    {
        var organizationId = await ActiveOrganizationAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();
        var invoiceId = (await DataAsync(await BuyAsync(admin, organizationId, 5))).GetProperty("invoiceId").GetGuid();
        var dueDate = (await DataAsync(await admin.GetAsync($"/api/admin/invoices/{invoiceId}"))).GetProperty("dueDate");
        Assert.Equal((true, false), (dueDate.GetProperty("canCancel").GetBoolean(), dueDate.GetProperty("canChange").GetBoolean()));

        (await admin.PostAsJsonAsync($"/api/admin/invoices/{invoiceId}/cancel", new { reason = "Bought by mistake." })).EnsureSuccessStatusCode();

        var subscription = await ReadAsync(organizationId);
        var invoice = ExtrasInvoice(subscription);
        Assert.Equal((InvoiceStatus.Cancelled, "Bought by mistake."), (invoice.Status, invoice.StatusReason));
        Assert.NotNull(invoice.CancelledBy);
        Assert.Equal(FeatureAdjustmentStatus.Cancelled, Assert.Single(subscription.FeatureAdjustments).Status);
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);
        Assert.Single(subscription.Invoices, item => item.Kind == InvoiceKind.Extras);
        (await BuyAsync(admin, organizationId, 5)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task PaidExtras_CountTowardsThePlansMaximum()
    {
        var organizationId = await ActiveOrganizationAsync();
        var admin = await _factory.CreateSystemAdminClientAsync();
        var invoiceId = (await DataAsync(await BuyAsync(admin, organizationId, 5))).GetProperty("invoiceId").GetGuid();
        (await PayAsync(admin, invoiceId, Today)).EnsureSuccessStatusCode();

        using var response = await BuyAsync(admin, organizationId, 5);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("at most 0 more", (await ErrorsAsync(response))[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task Polar_WithASavedCard_ChargesIt_AndSendsNoInvoiceEmail()
    {
        _factory.Polar.HasSavedCard = true;
        var organizationId = await PolarOrganizationAsync(polarCustomer: true);
        var admin = await _factory.CreateSystemAdminClientAsync();

        await DataAsync(await BuyAsync(admin, organizationId, 5));

        var invoice = ExtrasInvoice(await ReadAsync(organizationId));
        Assert.Equal([invoice.Id], _factory.Polar.ChargedInvoiceIds);
        Assert.Equal(InvoiceStatus.Open, invoice.Status);
        Assert.Empty(await ReadEmailsAsync(invoice.Id));
    }

    [Fact]
    public async Task Polar_ACardChargeThatSucceeds_IsPaidByTheWebhook_AndTheOwnerToldItWasPaid()
    {
        _factory.Polar.HasSavedCard = true;
        var organizationId = await PolarOrganizationAsync(polarCustomer: true);
        var admin = await _factory.CreateSystemAdminClientAsync();
        await DataAsync(await BuyAsync(admin, organizationId, 5));
        var invoice = ExtrasInvoice(await ReadAsync(organizationId));

        await OrderPaidAsync(invoice.Id);

        var subscription = await ReadAsync(organizationId);
        Assert.Equal(InvoiceStatus.Paid, ExtrasInvoice(subscription).Status);
        Assert.Equal(FeatureAdjustmentStatus.Active, Assert.Single(subscription.FeatureAdjustments).Status);
        var email = Assert.Single(await ReadEmailsAsync(invoice.Id));
        Assert.Equal($"Payment received for {invoice.Number}", email.Subject);
    }

    [Fact]
    public async Task Polar_WithoutASavedCard_EmailsThePayLink_AndChargesNothing()
    {
        var organizationId = await PolarOrganizationAsync(polarCustomer: false);
        var admin = await _factory.CreateSystemAdminClientAsync();

        await DataAsync(await BuyAsync(admin, organizationId, 5));

        var invoice = ExtrasInvoice(await ReadAsync(organizationId));
        Assert.Empty(_factory.Polar.ChargedInvoiceIds);
        var email = Assert.Single(await ReadEmailsAsync(invoice.Id));
        Assert.Equal("Your invoice for extras on Suites Co", email.Subject);
        Assert.Contains($"/pay/{invoice.Id}", email.HtmlBody);
    }

    [Theory]
    [InlineData("declined", "Your payment could not be processed")]
    [InlineData("bank check", "Action required: confirm your payment")]
    [InlineData("polar failing", "Your invoice for extras on Suites Co")]
    [InlineData("card charges not enabled", "Your invoice for extras on Suites Co")]
    public async Task Polar_ACardChargeThatDoesNotGoThrough_EmailsTheOwnerAWayToPay(string outcome, string subject)
    {
        _factory.Polar.HasSavedCard = true;
        _factory.Polar.ThrowOnCharge = outcome == "polar failing";
        _factory.Polar.ChargeResult = outcome switch
        {
            "declined" => new PolarChargeResult(false, false, false, null),
            "bank check" => new PolarChargeResult(false, true, false, "https://sandbox.polar.sh/confirm"),
            _ => new PolarChargeResult(false, false, true, null)
        };
        var organizationId = await PolarOrganizationAsync(polarCustomer: true);
        var admin = await _factory.CreateSystemAdminClientAsync();

        await DataAsync(await BuyAsync(admin, organizationId, 5));

        var invoice = ExtrasInvoice(await ReadAsync(organizationId));
        Assert.Equal(InvoiceStatus.Open, invoice.Status);
        Assert.Equal(subject, Assert.Single(await ReadEmailsAsync(invoice.Id)).Subject);
    }

    [Fact]
    public async Task Cash_IsNeverChargedToACard()
    {
        _factory.Polar.HasSavedCard = true;
        var organizationId = await ActiveOrganizationAsync();
        await SetPolarCustomerAsync(organizationId);
        var admin = await _factory.CreateSystemAdminClientAsync();

        await DataAsync(await BuyAsync(admin, organizationId, 5));

        Assert.Empty(_factory.Polar.ChargedInvoiceIds);
    }

    [Fact]
    public async Task Polar_PayingOnline_SavesTheOrganizationsPolarCustomer()
    {
        var organizationId = await PolarOrganizationAsync(polarCustomer: false);
        var admin = await _factory.CreateSystemAdminClientAsync();
        await DataAsync(await BuyAsync(admin, organizationId, 5));
        var invoice = ExtrasInvoice(await ReadAsync(organizationId));

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<PolarPaymentService>().CreateCheckoutSessionAsync(invoice.Id);

        Assert.Equal($"polar_cu_{organizationId:N}", await ReadPolarCustomerAsync(organizationId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Polar_APaidOrder_SavesTheCustomerItWasPaidBy(bool anotherCustomerSaved)
    {
        var organizationId = await PolarOrganizationAsync(polarCustomer: anotherCustomerSaved);
        var admin = await _factory.CreateSystemAdminClientAsync();
        await DataAsync(await BuyAsync(admin, organizationId, 5));
        var invoice = ExtrasInvoice(await ReadAsync(organizationId));

        await OrderPaidAsync(invoice.Id, customerId: "polar_cu_from_the_order");

        Assert.Equal("polar_cu_from_the_order", await ReadPolarCustomerAsync(organizationId));
        Assert.Equal(InvoiceStatus.Paid, ExtrasInvoice(await ReadAsync(organizationId)).Status);
    }

    #region Private helpers

    // An active organization whose subscription is paid online with Polar.
    private async Task<Guid> PolarOrganizationAsync(bool polarCustomer)
    {
        var organizationId = await ActiveOrganizationAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var polarId = await context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Polar).Select(gateway => gateway.Id).SingleAsync();
        var subscriptionId = await context.TenantSubscriptions.IgnoreQueryFilters()
            .Where(item => item.TenantId == organizationId && item.IsCurrent).Select(item => item.Id).SingleAsync();
        await context.SubscriptionPlanPrices.IgnoreQueryFilters().Where(price => price.TenantSubscriptionId == subscriptionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(price => price.BillingGatewayId, polarId));
        if (polarCustomer)
            await SetPolarCustomerAsync(organizationId);
        return organizationId;
    }

    private async Task SetPolarCustomerAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Organizations.IgnoreQueryFilters().Where(item => item.Id == organizationId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.PolarCustomerId, $"polar_cu_{organizationId:N}"));
    }

    private async Task OrderPaidAsync(Guid invoiceId, string? customerId = null)
    {
        var body = JsonSerializer.Serialize(new { type = "order.paid", data = new { id = $"order_{invoiceId:N}", customer_id = customerId, metadata = new { invoice_id = invoiceId } } });
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PolarWebhookService>().ProcessAsync($"evt_{Guid.NewGuid():N}", "order.paid", body);
    }

    private async Task<string?> ReadPolarCustomerAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Organizations.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.Id == organizationId).Select(item => item.PolarCustomerId).SingleAsync();
    }

    private async Task<List<Billing.Core.Domain.Entities.Emails.EmailOutboxMessage>> ReadEmailsAsync(Guid invoiceId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.AsNoTracking()
            .Where(email => email.AttachedInvoiceId == invoiceId).ToListAsync();
    }

    // Paid, linked to Suites, and day 25 of a 31-day period.
    private async Task<Guid> ActiveOrganizationAsync()
    {
        var organizationId = await DueOrganizationAsync(_factory);
        await UpdateSubscriptionAsync(organizationId, periodStart: Today.AddDays(-24), periodEnd: Today.AddDays(7));
        return organizationId;
    }

    private static Task<HttpResponseMessage> BuyAsync(HttpClient admin, Guid organizationId, int users)
        => admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/extras",
            new { extras = new[] { new { applicationFeatureId = ApplicationFeatures.SuitesUsersId, quantity = users } } });

    private static Task<HttpResponseMessage> PayAsync(HttpClient admin, Guid invoiceId, DateOnly paidOn)
    {
        var form = new MultipartFormDataContent { { new StringContent(paidOn.ToString("yyyy-MM-dd")), "PaymentDate" } };
        return admin.PostAsync($"/api/admin/invoices/{invoiceId}/payments", form);
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await ErrorsAsync(response))[0].GetProperty("message").GetString());
    }

    private async Task UpdateSubscriptionAsync(Guid organizationId, SubscriptionStatus? status = null, DateOnly? periodStart = null, DateOnly? periodEnd = null)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(item => item.TenantId == organizationId && item.IsCurrent);
        subscription.Status = status ?? subscription.Status;
        subscription.CurrentPeriodStart = periodStart ?? subscription.CurrentPeriodStart;
        subscription.CurrentPeriodEnd = periodEnd ?? subscription.CurrentPeriodEnd;
        await context.SaveChangesAsync();
    }

    // As if the invoice was issued some days ago, still payable until the day after.
    private async Task MoveIssueDateBackAsync(Guid invoiceId, int days = 1)
    {
        using var scope = _factory.Services.CreateScope();
        var issuedOn = Today.AddDays(-days);
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters().Where(invoice => invoice.Id == invoiceId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(invoice => invoice.IssuedAt, issuedOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))
                .SetProperty(invoice => invoice.DueOn, issuedOn.AddDays(1))
                .SetProperty(invoice => invoice.OriginalDueOn, issuedOn.AddDays(1)));
    }

    private static BillingInvoice ExtrasInvoice(TenantSubscription subscription)
        => Assert.Single(subscription.Invoices, invoice => invoice.Kind == InvoiceKind.Extras);

    private async Task<TenantSubscription> ReadAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Include(item => item.Invoices).ThenInclude(invoice => invoice.Lines)
            .Include(item => item.FeatureAdjustments)
            .SingleAsync(item => item.TenantId == organizationId);
    }

    private async Task<Billing.Core.Domain.Entities.Emails.EmailOutboxMessage> ReadEmailAsync(Guid invoiceId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.AsNoTracking().SingleAsync(email => email.AttachedInvoiceId == invoiceId);
    }

    #endregion
}

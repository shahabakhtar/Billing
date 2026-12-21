using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Invoices;

[Collection(ApiCollection.Name)]
public class InvoiceActionTests
{
    private readonly BillingApiFactory _factory;

    public InvoiceActionTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task ExtendingADueDate_MovesIt_KeepsTheOriginal_MovesTheTrialEnd_AndRecordsWhy()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, trialDays: 14);

        using var response = await ExtendAsync(admin, created.InvoiceId, 3, "The transfer arrives on Wednesday.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (invoice, subscription, extension) = await ReadAsync(created.InvoiceId);
        Assert.Equal(Today.AddDays(17), invoice.DueOn);
        Assert.Equal(Today.AddDays(14), invoice.OriginalDueOn);
        Assert.Equal(Today.AddDays(17), DateOnly.FromDateTime(subscription.TrialEndsAt!.Value));
        Assert.Equal(SubscriptionStatus.Trialing, subscription.Status);
        Assert.Equal((Today.AddDays(14), Today.AddDays(17), "The transfer arrives on Wednesday."),
            (extension!.OldDueOn, extension.NewDueOn, extension.Reason));
        Assert.NotEqual(Guid.Empty, extension.ExtendedBy);

        var details = (await DataAsync(await admin.GetAsync($"/api/admin/invoices/{created.InvoiceId}"))).GetProperty("dueDate");
        Assert.True(details.GetProperty("isExtended").GetBoolean());
        Assert.Equal(3, details.GetProperty("extendedDays").GetInt32());
        Assert.Equal(Today.AddDays(21), DateOnly.Parse(details.GetProperty("latestDueOn").GetString()!));
    }

    [Fact]
    public async Task ABillingPeriod_CanBeExtendedOnlyOnce()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        (await ExtendAsync(admin, created.InvoiceId, 2, "First request.")).EnsureSuccessStatusCode();

        using var again = await ExtendAsync(admin, created.InvoiceId, 1, "Second request.");

        await AssertKeyedAsync(again, "Days", InvoiceActionService.AlreadyExtendedMessage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task ADayCountOutsideOneToSeven_IsRefused_OnTheDaysField(int days)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);

        using var response = await ExtendAsync(admin, created.InvoiceId, days, "Reason.");

        await AssertKeyedAsync(response, "Days", InvoiceDueDates.DaysMessage);
    }

    [Fact]
    public async Task AnExtensionWithoutAReason_IsRefused_OnTheReasonField()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);

        using var response = await ExtendAsync(admin, created.InvoiceId, 2, "   ");

        await AssertKeyedAsync(response, "Reason", "Give a reason.");
        Assert.Null((await ReadAsync(created.InvoiceId)).Extension);
    }

    [Fact]
    public async Task AfterTheDueDate_NeitherExtendingNorCancellingIsPossible()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        await SetDueAsync(created.InvoiceId, Today.AddDays(-1));

        using var extend = await ExtendAsync(admin, created.InvoiceId, 2, "Too late.");
        using var cancel = await CancelAsync(admin, created.InvoiceId, "Too late.", "CancelSubscription");

        Assert.Equal(HttpStatusCode.BadRequest, extend.StatusCode);
        Assert.Equal(InvoiceDueDates.PassedMessage, (await ErrorsAsync(extend))[0].GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, cancel.StatusCode);
        Assert.Equal(InvoiceStatus.Open, (await ReadAsync(created.InvoiceId)).Invoice.Status);
    }

    [Fact]
    public async Task APaidInvoice_CannotBeExtendedOrCancelled()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        using var form = new MultipartFormDataContent { { new StringContent(Today.ToString("yyyy-MM-dd")), "PaymentDate" } };
        (await admin.PostAsync($"/api/admin/invoices/{created.InvoiceId}/payments", form)).EnsureSuccessStatusCode();

        using var extend = await ExtendAsync(admin, created.InvoiceId, 2, "Reason.");
        using var cancel = await CancelAsync(admin, created.InvoiceId, "Reason.", "CancelSubscription");

        foreach (var (response, message) in new[] { (extend, InvoiceActionService.NotChangeableMessage), (cancel, InvoiceActionService.NotCancellableMessage) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(message, (await ErrorsAsync(response))[0].GetProperty("message").GetString());
        }
    }

    [Fact]
    public async Task AnExtendedInvoice_IsLeftAloneByTheJob_UntilItsNewDueDate()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        await SetDueAsync(created.InvoiceId, Today);
        (await ExtendAsync(admin, created.InvoiceId, 2, "Waiting for the bank.")).EnsureSuccessStatusCode();

        await RunJobAsync();

        var (invoice, subscription, _) = await ReadAsync(created.InvoiceId);
        Assert.Equal(InvoiceStatus.Open, invoice.Status);
        Assert.True(subscription.IsCurrent);
        Assert.Equal(SubscriptionStatus.Pending, subscription.Status);
    }

    [Fact]
    public async Task CancellingWithANewInvoice_ReplacesIt_KeepsThePlanAndExtras_AndTheSubscriptionCarriesOn()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, trialDays: 14,
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);
        var (before, _, _) = await ReadAsync(created.InvoiceId);
        var dueOn = before.DueOn.AddDays(3);

        using var response = await CancelAsync(admin, created.InvoiceId, "The billing address is wrong.", "IssueNewInvoice", dueOn);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await DataAsync(response);
        var newId = result.GetProperty("newInvoiceId").GetGuid();
        var (old, subscription, _) = await ReadAsync(created.InvoiceId);
        var (replacement, _, _) = await ReadAsync(newId);
        Assert.Equal(InvoiceStatus.Cancelled, old.Status);
        Assert.Equal("The billing address is wrong.", old.StatusReason);
        Assert.NotNull(old.CancelledBy);

        Assert.Equal(InvoiceStatus.Open, replacement.Status);
        Assert.Equal(old.Id, replacement.ReplacesInvoiceId);
        Assert.Equal(result.GetProperty("newInvoiceNumber").GetString(), replacement.Number);
        Assert.NotEqual(old.Number, replacement.Number);
        Assert.Equal(Today, DateOnly.FromDateTime(replacement.IssuedAt));
        Assert.Equal(dueOn, replacement.DueOn);
        Assert.Equal(old.OriginalDueOn, replacement.OriginalDueOn);
        Assert.Equal((old.PeriodStart, old.PeriodEnd, old.Total, old.Kind), (replacement.PeriodStart, replacement.PeriodEnd, replacement.Total, replacement.Kind));
        Assert.Equal(old.Lines.Count, replacement.Lines.Count);
        Assert.Equal(old.Lines.Sum(line => line.LineTotal), replacement.Lines.Sum(line => line.LineTotal));
        Assert.NotEmpty(replacement.PayerName);

        Assert.True(subscription.IsCurrent);
        Assert.Equal(SubscriptionStatus.Trialing, subscription.Status);
        Assert.Equal(dueOn, DateOnly.FromDateTime(subscription.TrialEndsAt!.Value));
        var extra = Assert.Single(subscription.FeatureAdjustments);
        Assert.Equal(replacement.Id, extra.BillingInvoiceId);
        Assert.Equal(FeatureAdjustmentStatus.PendingPayment, extra.Status);

        var details = (await DataAsync(await admin.GetAsync($"/api/admin/invoices/{replacement.Id}"))).GetProperty("dueDate");
        Assert.Equal(old.Number, details.GetProperty("replacesNumber").GetString());
        var oldDetails = (await DataAsync(await admin.GetAsync($"/api/admin/invoices/{old.Id}"))).GetProperty("dueDate");
        Assert.Equal(replacement.Number, oldDetails.GetProperty("replacedByNumber").GetString());
    }

    [Theory]
    [InlineData(-1, InvoiceDueDates.BeforeDueMessage)]
    [InlineData(8, InvoiceDueDates.BeyondLimitMessage)]
    public async Task AReplacementDueDate_OutsideTheAllowedRange_IsRefused_AndNothingIsCancelled(int days, string message)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        var (before, _, _) = await ReadAsync(created.InvoiceId);

        using var response = await CancelAsync(admin, created.InvoiceId, "Reason.", "IssueNewInvoice", before.DueOn.AddDays(days));

        await AssertKeyedAsync(response, "DueOn", message);
        Assert.Equal(InvoiceStatus.Open, (await ReadAsync(created.InvoiceId)).Invoice.Status);
    }

    [Fact]
    public async Task AReplacementKeepsTheLimitOfTheFirstInvoice_AcrossTheWholeChain()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        var (first, _, _) = await ReadAsync(created.InvoiceId);
        var second = (await DataAsync(await CancelAsync(admin, created.InvoiceId, "One.", "IssueNewInvoice", first.DueOn.AddDays(5))))
            .GetProperty("newInvoiceId").GetGuid();

        using var third = await CancelAsync(admin, second, "Two.", "IssueNewInvoice", first.DueOn.AddDays(7));
        var thirdId = (await DataAsync(third)).GetProperty("newInvoiceId").GetGuid();
        using var tooFar = await CancelAsync(admin, thirdId, "Three.", "IssueNewInvoice", first.DueOn.AddDays(8));

        await AssertKeyedAsync(tooFar, "DueOn", InvoiceDueDates.BeyondLimitMessage);
        Assert.Equal(first.DueOn.AddDays(7), (await ReadAsync(thirdId)).Invoice.DueOn);
    }

    [Fact]
    public async Task CancellingWithTheSubscription_EndsItAsStoppedByAdmin_AndCancelsTheWaitingExtras()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin,
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);

        using var response = await CancelAsync(admin, created.InvoiceId, "The customer closed the account.", "CancelSubscription");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await DataAsync(response);
        Assert.False(result.TryGetProperty("newInvoiceId", out var newId) && newId.ValueKind != JsonValueKind.Null);
        var (invoice, subscription, _) = await ReadAsync(created.InvoiceId);
        Assert.Equal(InvoiceStatus.Cancelled, invoice.Status);
        Assert.Equal(SubscriptionStatus.Cancelled, subscription.Status);
        Assert.Equal(SubscriptionCancellationReason.StoppedByAdmin, subscription.CancellationReason);
        Assert.False(subscription.IsCurrent);
        Assert.Equal(FeatureAdjustmentStatus.Cancelled, Assert.Single(subscription.FeatureAdjustments).Status);
        using var scope = _factory.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
            .CountAsync(item => item.TenantId == created.OrganizationId));
    }

    [Fact]
    public async Task ACancellationWithoutAReason_IsRefused_OnTheReasonField()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);

        using var response = await CancelAsync(admin, created.InvoiceId, "", "CancelSubscription");

        await AssertKeyedAsync(response, "Reason", "Give a reason.");
        Assert.Equal(InvoiceStatus.Open, (await ReadAsync(created.InvoiceId)).Invoice.Status);
    }

    [Fact]
    public async Task ANewInvoiceWithoutADueDate_IsRefused_OnTheDueDateField()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);

        using var response = await CancelAsync(admin, created.InvoiceId, "Reason.", "IssueNewInvoice");

        await AssertKeyedAsync(response, "DueOn", "Choose a due date for the new invoice.");
    }

    [Fact]
    public async Task APaymentMadeBeforeTheReplacementWasIssued_CanStillBeRecorded()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        await SetIssuedAsync(created.InvoiceId, Today.AddDays(-3));
        var (before, _, _) = await ReadAsync(created.InvoiceId);
        var newId = (await DataAsync(await CancelAsync(admin, created.InvoiceId, "Reason.", "IssueNewInvoice", before.DueOn)))
            .GetProperty("newInvoiceId").GetGuid();

        var options = await DataAsync(await admin.GetAsync($"/api/admin/invoices/{newId}/payment-options"));
        using var form = new MultipartFormDataContent { { new StringContent(Today.AddDays(-2).ToString("yyyy-MM-dd")), "PaymentDate" } };
        using var paid = await admin.PostAsync($"/api/admin/invoices/{newId}/payments", form);

        Assert.Equal(Today.AddDays(-3), DateOnly.Parse(options.GetProperty("earliestDate").GetString()!));
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal(InvoiceStatus.Paid, (await ReadAsync(newId)).Invoice.Status);
    }

    [Fact]
    public async Task ACancelledReplacement_FreesTheRenewalRuleForTheNextOne_WithoutBreakingTheUniqueIndex()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);

        using var first = await CancelAsync(admin, created.InvoiceId, "One.", "IssueNewInvoice", Today.AddDays(7));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var unpaid = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
            .CountAsync(item => item.TenantId == created.OrganizationId && item.Status == InvoiceStatus.Open);
        Assert.Equal(1, unpaid);
    }

    private static Task<HttpResponseMessage> ExtendAsync(HttpClient client, Guid invoiceId, int days, string reason)
        => client.PostAsJsonAsync($"/api/admin/invoices/{invoiceId}/extend-due-date", new { days, reason });

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid invoiceId, string reason, string choice, DateOnly? dueOn = null)
        => client.PostAsJsonAsync($"/api/admin/invoices/{invoiceId}/cancel", new { reason, choice, dueOn });

    private static async Task AssertKeyedAsync(HttpResponseMessage response, string key, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single(await ErrorsAsync(response));
        Assert.Equal(key, error.GetProperty("key").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
    }

    private sealed record Created(Guid OrganizationId, Guid InvoiceId);

    private async Task<Created> CreateAsync(HttpClient admin, int trialDays = 0, object[]? extras = null)
    {
        var planId = await PublishedPlanAsync(_factory, admin, trialDays);
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Action Co", NewEmail(), extras));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();

        using var scope = _factory.Services.CreateScope();
        var invoiceId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
            .Where(invoice => invoice.TenantId == organizationId)
            .Select(invoice => invoice.Id)
            .SingleAsync();
        return new Created(organizationId, invoiceId);
    }

    private async Task<(BillingInvoice Invoice, TenantSubscription Subscription, InvoiceDueDateExtension? Extension)> ReadAsync(Guid invoiceId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().AsNoTracking().Include(item => item.Lines)
            .SingleAsync(item => item.Id == invoiceId);
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking().Include(item => item.FeatureAdjustments)
            .SingleAsync(item => item.Id == invoice.TenantSubscriptionId);
        var extension = await context.InvoiceDueDateExtensions.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(item => item.BillingInvoiceId == invoiceId);
        return (invoice, subscription, extension);
    }

    // Stands in for time passing: moves the due date (and a trial end that follows it) without going through the actions.
    private async Task SetDueAsync(Guid invoiceId, DateOnly due)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.Id == invoiceId);
        invoice.DueOn = due;
        invoice.OriginalDueOn = due;
        invoice.IssuedAt = due.AddDays(-14).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(item => item.Id == invoice.TenantSubscriptionId);
        if (subscription.Status == SubscriptionStatus.Trialing)
            subscription.TrialEndsAt = due.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        await context.SaveChangesAsync();
    }

    private async Task SetIssuedAsync(Guid invoiceId, DateOnly issued)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.Id == invoiceId);
        invoice.IssuedAt = issued.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        await context.SaveChangesAsync();
    }

    private async Task RunJobAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices();
    }
}

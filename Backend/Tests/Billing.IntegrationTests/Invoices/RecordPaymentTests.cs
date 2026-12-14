using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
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
public class RecordPaymentTests
{
    private static readonly byte[] Receipt = Encoding.ASCII.GetBytes("%PDF-1.4 deposit slip");

    private readonly BillingApiFactory _factory;

    public RecordPaymentTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task RecordingDuringATrial_PaysTheInvoice_StartsThePeriodThatDay_AndQueuesTheEmail()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin, trialDays: 14,
            extras: [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);
        var reference = $"TRX-{Guid.NewGuid():N}";

        var options = await DataAsync(await admin.GetAsync($"/api/admin/invoices/{created.InvoiceId}/payment-options"));
        using var response = await PayAsync(admin, created.InvoiceId, Today, reference, "Paid into the company account.", ("slip.pdf", Receipt));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var periodEnd = BillingPeriod.NextStart(Today, BillingInterval.Monthly);
        Assert.True(options.GetProperty("endsTrial").GetBoolean());
        Assert.StartsWith("5 extra ", options.GetProperty("extras").GetString());
        Assert.Equal("Ayesha Khan", options.GetProperty("ownerName").GetString());
        Assert.Equal(BillingPeriod.LastDay(periodEnd), DateOnly.Parse(options.GetProperty("periodLastDay").GetString()!));

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().AsNoTracking().Include(item => item.Lines)
            .SingleAsync(item => item.Id == created.InvoiceId);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(Today, invoice.PeriodStart);
        Assert.Equal(periodEnd, invoice.PeriodEnd);
        Assert.All(invoice.Lines, line => Assert.Equal((Today, periodEnd), (line.PeriodStart, line.PeriodEnd)));

        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking().Include(item => item.FeatureAdjustments)
            .SingleAsync(item => item.Id == invoice.TenantSubscriptionId);
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);
        Assert.Equal(Today, subscription.CurrentPeriodStart);
        Assert.Equal(periodEnd, subscription.CurrentPeriodEnd);
        Assert.Equal(Today, DateOnly.FromDateTime(subscription.TrialEndsAt!.Value));
        var extra = Assert.Single(subscription.FeatureAdjustments);
        Assert.Equal(FeatureAdjustmentStatus.Active, extra.Status);
        Assert.Equal(Today, DateOnly.FromDateTime(extra.EffectiveFrom));

        var payment = await context.BillingInvoicePayments.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.BillingInvoiceId == invoice.Id);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(invoice.Total, payment.Amount);
        Assert.Equal(reference, payment.ExternalPaymentId);
        Assert.NotNull(payment.RecordedBy);
        Assert.NotNull(payment.AttachmentFileId);

        var email = await context.EmailOutboxMessages.AsNoTracking()
            .SingleAsync(message => message.ToEmail == created.OwnerEmail && message.Subject.StartsWith("Payment received"));
        Assert.Equal(invoice.Id, email.AttachedInvoiceId);
        Assert.Contains(reference, email.HtmlBody);

        var details = await DataAsync(await admin.GetAsync($"/api/admin/invoices/{invoice.Id}"));
        Assert.Equal("Active", details.GetProperty("subscriptionStatus").GetString());
        Assert.Equal("Paid", details.GetProperty("invoice").GetProperty("status").GetString());
        Assert.Equal("slip.pdf", details.GetProperty("payment").GetProperty("receipt").GetProperty("fileName").GetString());
        using var download = await admin.GetAsync($"/api/admin/invoices/{invoice.Id}/receipt");
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Receipt, await download.Content.ReadAsByteArrayAsync());

        using var ledger = await admin.PostAsJsonAsync($"/api/admin/organizations/{created.OrganizationId}/ledger/list", new { });
        Assert.Equal(0m, (await DataAsync(ledger)).GetProperty("balanceOwed").GetDecimal());
    }

    [Fact]
    public async Task APaidInvoice_CannotBePaidAgain()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        (await PayAsync(admin, created.InvoiceId, Today)).EnsureSuccessStatusCode();

        using var again = await PayAsync(admin, created.InvoiceId, Today);

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(PaymentService.AlreadyPaidMessage, (await ErrorsAsync(again))[0].GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(1, PaymentDates.FutureMessage)]
    [InlineData(-1, PaymentDates.BeforeIssueMessage)]
    public async Task ADateOutsideTheInvoice_IsRefused_OnTheDateField(int days, string message)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);

        using var response = await PayAsync(admin, created.InvoiceId, Today.AddDays(days));

        await AssertRefusedAsync(response, "PaymentDate", message, created.InvoiceId);
    }

    [Fact]
    public async Task AReferenceOnAnotherPayment_IsRefused_OnTheReferenceField()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var reference = $"TRX-{Guid.NewGuid():N}";
        (await PayAsync(admin, (await CreateAsync(admin)).InvoiceId, Today, reference)).EnsureSuccessStatusCode();
        var second = await CreateAsync(admin);

        using var response = await PayAsync(admin, second.InvoiceId, Today, reference);

        await AssertRefusedAsync(response, "Reference", PaymentService.ReferenceUsedMessage, second.InvoiceId);
    }

    [Fact]
    public async Task AReceiptThatIsNotAPdfOrImage_IsRefused_AndNothingIsRecorded()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);

        using var response = await PayAsync(admin, created.InvoiceId, Today, receipt: ("slip.pdf", Encoding.ASCII.GetBytes("plain text")));

        await AssertRefusedAsync(response, "Receipt", "Attach a PDF, JPG or PNG file.", created.InvoiceId);
    }

    [Fact]
    public async Task ReadingInvoices_DoesNotAllowRecordingPayments()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var created = await CreateAsync(admin);
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.InvoicesRead);

        using var list = await reader.PostAsJsonAsync("/api/admin/invoices/list", new { });
        using var details = await reader.GetAsync($"/api/admin/invoices/{created.InvoiceId}");
        using var options = await reader.GetAsync($"/api/admin/invoices/{created.InvoiceId}/payment-options");
        using var pay = await PayAsync(reader, created.InvoiceId, Today);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, options.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, pay.StatusCode);
    }

    [Fact]
    public async Task TheList_FindsInvoicesByOrganizationName_AndFiltersByStatus()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Zenith {Guid.NewGuid():N}";
        var created = await CreateAsync(admin, name: name);

        var open = await ListAsync(admin, name, "Open");
        var paid = await ListAsync(admin, name, "Paid");

        var item = Assert.Single(open);
        Assert.Equal(created.InvoiceId, item.GetProperty("id").GetGuid());
        Assert.Equal(name, item.GetProperty("organizationName").GetString());
        Assert.Empty(paid);
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient client, string search, string status)
    {
        using var response = await client.PostAsJsonAsync("/api/admin/invoices/list",
            new { searchTerm = search, filters = new { status = new[] { status } } });
        return (await DataAsync(response)).GetProperty("items").EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private sealed record Created(Guid OrganizationId, Guid InvoiceId, string OwnerEmail);

    private async Task<Created> CreateAsync(HttpClient admin, int trialDays = 0, object[]? extras = null, string name = "Payer Co")
    {
        var planId = await PublishedPlanAsync(_factory, admin, trialDays);
        var ownerEmail = NewEmail();
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name, ownerEmail, extras));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();

        using var scope = _factory.Services.CreateScope();
        var invoiceId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
            .Where(invoice => invoice.TenantId == organizationId)
            .Select(invoice => invoice.Id)
            .SingleAsync();
        return new Created(organizationId, invoiceId, ownerEmail);
    }

    private static async Task<HttpResponseMessage> PayAsync(
        HttpClient client, Guid invoiceId, DateOnly paidOn, string? reference = null, string? notes = null,
        (string Name, byte[] Content)? receipt = null)
    {
        using var form = new MultipartFormDataContent { { new StringContent(paidOn.ToString("yyyy-MM-dd")), "PaymentDate" } };
        if (reference != null)
            form.Add(new StringContent(reference), "Reference");
        if (notes != null)
            form.Add(new StringContent(notes), "Notes");
        if (receipt is { } file)
        {
            var content = new ByteArrayContent(file.Content);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(content, "receipt", file.Name);
        }
        return await client.PostAsync($"/api/admin/invoices/{invoiceId}/payments", form);
    }

    private async Task AssertRefusedAsync(HttpResponseMessage response, string key, string message, Guid invoiceId)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single(await ErrorsAsync(response));
        Assert.Equal(key, error.GetProperty("key").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(InvoiceStatus.Open,
            await context.BillingInvoices.IgnoreQueryFilters().Where(invoice => invoice.Id == invoiceId).Select(invoice => invoice.Status).SingleAsync());
        Assert.False(await context.BillingInvoicePayments.IgnoreQueryFilters().AnyAsync(payment => payment.BillingInvoiceId == invoiceId));
    }
}

using System.Net;
using System.Net.Http.Json;
using Billing.Core.Domain.Entities.Billing;
using Billing.Core.Domain.Entities.Emails;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Invoices;

// Each test creates an organization on a Cash plan; its First invoice is unpaid and was emailed with the welcome email.
[Collection(ApiCollection.Name)]
public class ResendInvoiceEmailTests
{
    private readonly BillingApiFactory _factory;

    public ResendInvoiceEmailTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ACashInvoice_IsEmailedAgain_WithTheCashInstructionsAndItsPdf()
    {
        var (admin, invoice, ownerEmail) = await UnpaidInvoiceAsync();

        using var response = await ResendAsync(admin, invoice.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var email = await NewestEmailAsync(invoice.Id);
        Assert.Equal(ownerEmail, email.ToEmail);
        Assert.Equal(EmailOutboxStatus.Pending, email.Status);
        Assert.StartsWith($"Invoice {invoice.Number}", email.Subject);
        Assert.Contains("How to pay", email.HtmlBody);
        Assert.DoesNotContain($"/pay/{invoice.Id}", email.HtmlBody);
    }

    [Fact]
    public async Task AnOnlineInvoice_IsEmailedAgain_WithThePayButton()
    {
        var (admin, invoice, ownerEmail) = await UnpaidInvoiceAsync(polar: true);

        using var response = await ResendAsync(admin, invoice.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var email = await NewestEmailAsync(invoice.Id);
        Assert.Equal(ownerEmail, email.ToEmail);
        Assert.StartsWith($"Invoice {invoice.Number}", email.Subject);
        Assert.Contains($"/pay/{invoice.Id}", email.HtmlBody);
    }

    [Theory]
    [InlineData(InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Cancelled)]
    [InlineData(InvoiceStatus.Expired)]
    public async Task AnInvoiceThatIsNotUnpaid_IsNotEmailedAgain(InvoiceStatus status)
    {
        var (admin, invoice, _) = await UnpaidInvoiceAsync();
        await ChangeInvoiceAsync(invoice.Id, status);

        using var response = await ResendAsync(admin, invoice.Id);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Only an unpaid invoice", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await CountEmailsAsync(invoice.Id));
    }

    [Fact]
    public async Task WhileAnEmailOfTheInvoiceIsStillWaiting_NoSecondOneIsQueued()
    {
        var (admin, invoice, _) = await UnpaidInvoiceAsync(markSent: false);

        using var response = await ResendAsync(admin, invoice.Id);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("still waiting to be sent", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await CountEmailsAsync(invoice.Id));
    }

    [Fact]
    public async Task TheInvoicePage_ShowsTheLastEmail()
    {
        var (admin, invoice, ownerEmail) = await UnpaidInvoiceAsync();

        var lastEmail = (await DataAsync(await admin.GetAsync($"/api/admin/invoices/{invoice.Id}"))).GetProperty("lastEmail");

        Assert.Equal(ownerEmail, lastEmail.GetProperty("toEmail").GetString());
        Assert.Equal("Sent", lastEmail.GetProperty("status").GetString());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, lastEmail.GetProperty("sentAt").ValueKind);
    }

    #region Private helpers

    private static Task<HttpResponseMessage> ResendAsync(HttpClient admin, Guid invoiceId)
        => admin.PostAsJsonAsync($"/api/admin/invoices/{invoiceId}/resend-email", new { });

    // markSent: the welcome email has gone out, so nothing of this invoice is waiting.
    private async Task<(HttpClient Admin, BillingInvoice Invoice, string OwnerEmail)> UnpaidInvoiceAsync(bool polar = false, bool markSent = true)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        using var created = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Resend Co", ownerEmail));
        var organizationId = (await DataAsync(created)).GetProperty("id").GetGuid();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.TenantId == organizationId);
        if (polar)
        {
            var polarId = await context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Polar).Select(gateway => gateway.Id).SingleAsync();
            await context.BillingInvoices.IgnoreQueryFilters().Where(item => item.Id == invoice.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.BillingGatewayId, polarId));
        }
        if (markSent)
            await context.EmailOutboxMessages.Where(email => email.AttachedInvoiceId == invoice.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(email => email.Status, EmailOutboxStatus.Sent).SetProperty(email => email.SentAt, DateTime.UtcNow));
        return (admin, invoice, ownerEmail);
    }

    private async Task ChangeInvoiceAsync(Guid invoiceId, InvoiceStatus status)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters().Where(item => item.Id == invoiceId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, status));
    }

    private async Task<EmailOutboxMessage> NewestEmailAsync(Guid invoiceId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.AsNoTracking()
            .Where(email => email.AttachedInvoiceId == invoiceId).OrderByDescending(email => email.CreatedAt).FirstAsync();
    }

    private async Task<int> CountEmailsAsync(Guid invoiceId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.CountAsync(email => email.AttachedInvoiceId == invoiceId);
    }

    #endregion
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

[Collection(ApiCollection.Name)]
public class OrganizationReadTests
{
    private readonly BillingApiFactory _factory;

    public OrganizationReadTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task List_FindsAnOrganizationByItsOwnersEmail_WithItsCurrentPlan()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        var created = await CreateAsync(admin, planId, "Listed Co", ownerEmail);

        var items = await ListAsync(admin, new { searchTerm = ownerEmail });

        var item = Assert.Single(items);
        Assert.Equal(created, item.GetProperty("id").GetGuid());
        Assert.Equal("Ayesha Khan", item.GetProperty("ownerName").GetString());
        Assert.Equal(CreateOrganizationTests.Country, item.GetProperty("countryCode").GetString());
        var subscription = item.GetProperty("subscription");
        Assert.Equal(planId, subscription.GetProperty("planId").GetGuid());
        Assert.Equal("Pending", subscription.GetProperty("status").GetString());
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7), DateOnly.Parse(subscription.GetProperty("nextDate").GetString()!));
    }

    [Fact]
    public async Task List_FiltersByTheSubscriptionsStatus()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plain = await PublishedPlanAsync(_factory, admin);
        var withTrial = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var prefix = $"Filter {Guid.NewGuid():N}"[..15];
        await CreateAsync(admin, plain, prefix + " Pending", NewEmail());
        var trialing = await CreateAsync(admin, withTrial, prefix + " Trial", NewEmail());

        var items = await ListAsync(admin, new { searchTerm = prefix, filters = new { status = new[] { "Trialing" } } });

        Assert.Equal(trialing, Assert.Single(items).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Get_ShowsTheDetailsOwnerAndTheSubscriptionsCopyWithExtrasWaitingForPayment()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        var id = await CreateAsync(admin, planId, "Page Co", ownerEmail,
            [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);

        var page = await GetAsync(admin, $"/api/admin/organizations/{id}");

        Assert.Equal("From11To50", page.GetProperty("companySize").GetString());
        Assert.Equal("PKR", page.GetProperty("currency").GetString());
        Assert.Contains("Reykjavik", page.GetProperty("address").GetString());
        var owner = Assert.Single(page.GetProperty("users").EnumerateArray());
        Assert.True(owner.GetProperty("isOwner").GetBoolean());
        Assert.Equal(ownerEmail, owner.GetProperty("email").GetString());
        Assert.Equal(1, page.GetProperty("invoiceCount").GetInt32());
        var nextInvoice = page.GetProperty("nextInvoice");
        Assert.Equal(5300m, nextInvoice.GetProperty("total").GetDecimal());

        var subscription = page.GetProperty("subscription");
        Assert.Equal("Pending", subscription.GetProperty("status").GetString());
        Assert.Equal(5000m, subscription.GetProperty("amount").GetDecimal());
        var timeLinks = Assert.Single(subscription.GetProperty("applications").EnumerateArray());
        var users = timeLinks.GetProperty("features").EnumerateArray()
            .Single(feature => feature.GetProperty("applicationFeatureId").GetGuid() == ApplicationFeatures.TimeLinksUsersId);
        Assert.Equal(5, users.GetProperty("pendingExtra").GetInt32());
        Assert.Equal(0, users.GetProperty("activeExtra").GetInt32());
        Assert.Equal(nextInvoice.GetProperty("number").GetString(), users.GetProperty("pendingInvoiceNumber").GetString());
        // Every application is listed; only TimeLinks is in this plan.
        var inPlan = page.GetProperty("applications").EnumerateArray()
            .Where(application => application.GetProperty("inPlan").GetBoolean()).Select(application => application.GetProperty("applicationId").GetGuid());
        Assert.Equal([Applications.TimeLinksId], inPlan);
        Assert.True(page.GetProperty("applications").GetArrayLength() > 1);
    }

    [Fact]
    public async Task Invoices_ListTheOrganizationsInvoices_AndShowOneAsIssued()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        var id = await CreateAsync(admin, planId, "Invoice Co", ownerEmail,
            [new { applicationFeatureId = ApplicationFeatures.TimeLinksUsersId, quantity = 5 }]);

        var list = await InvoicesAsync(admin, id, new { });
        var row = Assert.Single(list);
        var invoiceId = row.GetProperty("id").GetGuid();
        var invoice = await GetAsync(admin, $"/api/admin/organizations/{id}/invoices/{invoiceId}");

        Assert.Equal("First", row.GetProperty("kind").GetString());
        Assert.Equal("Open", invoice.GetProperty("status").GetString());
        Assert.Equal(5300m, invoice.GetProperty("amountDue").GetDecimal());
        Assert.Equal(ownerEmail, invoice.GetProperty("payerEmail").GetString());
        Assert.Equal("Cash", invoice.GetProperty("gatewayName").GetString());
        var lines = invoice.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(["Plan", "ExtraUnits"], lines.Select(line => line.GetProperty("lineType").GetString()));
        Assert.Equal(DateOnly.Parse(invoice.GetProperty("dueOn").GetString()!), DateOnly.Parse(invoice.GetProperty("payableUntil").GetString()!));
    }

    [Fact]
    public async Task Invoices_AreFilteredByStatusKindNumberAmountAndDates()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var id = await CreateAsync(admin, planId, "Filter Invoices Co", NewEmail());
        var number = (await InvoicesAsync(admin, id, new { }))[0].GetProperty("number").GetString()!;
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var yesterday = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");

        Assert.Single(await InvoicesAsync(admin, id, new { filters = new { status = new[] { "Open" }, kind = new[] { "First" } } }));
        Assert.Empty(await InvoicesAsync(admin, id, new { filters = new { status = new[] { "Paid" } } }));
        Assert.Empty(await InvoicesAsync(admin, id, new { filters = new { kind = new[] { "Renewal", "Extras" } } }));
        Assert.Single(await InvoicesAsync(admin, id, new { searchTerm = number[^6..].ToLowerInvariant() }));
        Assert.Empty(await InvoicesAsync(admin, id, new { searchTerm = "NOPE-999" }));
        Assert.Single(await InvoicesAsync(admin, id, new { filters = new { amountMin = 1, amountMax = 100000 } }));
        Assert.Empty(await InvoicesAsync(admin, id, new { filters = new { amountMin = 100000 } }));
        Assert.Single(await InvoicesAsync(admin, id, new { filters = new { issuedFrom = today, issuedTo = today } }));
        Assert.Empty(await InvoicesAsync(admin, id, new { filters = new { issuedTo = yesterday } }));
    }

    [Fact]
    public async Task Invoices_ListNewestFirst()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var id = await CreateAsync(admin, planId, "Newest Invoices Co", NewEmail());

        string olderNumber;
        var newerNumber = $"INV-TEST-{Guid.NewGuid():N}";
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var older = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(invoice => invoice.TenantId == id);
            older.IssuedAt = DateTime.UtcNow.AddDays(-1);
            olderNumber = older.Number;
            context.BillingInvoices.Add(new BillingInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = older.TenantId,
                TenantSubscriptionId = older.TenantSubscriptionId,
                BillingPlanVersionId = older.BillingPlanVersionId,
                BillingPlanPriceId = older.BillingPlanPriceId,
                BillingGatewayId = older.BillingGatewayId,
                Number = newerNumber,
                Kind = InvoiceKind.Extras,
                Status = InvoiceStatus.Open,
                Currency = older.Currency,
                Total = older.Total,
                PlanNameSnapshot = older.PlanNameSnapshot,
                VersionNumberSnapshot = older.VersionNumberSnapshot,
                RegionCodeSnapshot = older.RegionCodeSnapshot,
                IntervalSnapshot = older.IntervalSnapshot,
                SellerName = older.SellerName,
                SellerAddress = older.SellerAddress,
                SellerEmail = older.SellerEmail,
                PayerName = older.PayerName,
                PayerAddress = older.PayerAddress,
                PayerEmail = older.PayerEmail,
                PeriodStart = older.PeriodStart,
                PeriodEnd = older.PeriodEnd,
                IssuedAt = DateTime.UtcNow,
                DueOn = older.DueOn,
                OriginalDueOn = older.OriginalDueOn
            });
            await context.SaveChangesAsync();
        }

        var list = await InvoicesAsync(admin, id, new { });

        Assert.Equal([newerNumber, olderNumber], list.Select(item => item.GetProperty("number").GetString()));
    }

    [Fact]
    public async Task InvoiceView_CarriesThePdfsOwnWords()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin, trialDays: 14);
        var id = await CreateAsync(admin, planId, "Words Co", NewEmail());
        var invoiceId = (await InvoicesAsync(admin, id, new { }))[0].GetProperty("id").GetGuid();

        var invoice = await GetAsync(admin, $"/api/admin/organizations/{id}/invoices/{invoiceId}");

        Assert.Equal("OPEN", invoice.GetProperty("statusLabel").GetString());
        Assert.Equal("First invoice", invoice.GetProperty("kindLabel").GetString());
        Assert.Equal("Cash or bank transfer", invoice.GetProperty("payWith").GetString());
        Assert.Contains(invoice.GetProperty("number").GetString()!, invoice.GetProperty("howToPay").GetString());
        Assert.NotEmpty(invoice.GetProperty("applications").EnumerateArray());
        Assert.False(string.IsNullOrEmpty(invoice.GetProperty("regionCode").GetString()));
        Assert.NotNull(invoice.GetProperty("trialEndsAt").GetString());
        var period = invoice.GetProperty("lines")[0].GetProperty("periodText").GetString();
        Assert.Contains("or one month from the day it is paid", period);
    }

    [Fact]
    public async Task InvoicePdf_IsTheSameDocumentAsTheEmail_AndStaysInsideItsOrganization()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var first = await CreateAsync(admin, planId, "Pdf Co", NewEmail());
        var second = await CreateAsync(admin, planId, "Other Pdf Co", NewEmail());
        var invoiceId = (await InvoicesAsync(admin, first, new { }))[0].GetProperty("id").GetGuid();

        using var response = await admin.GetAsync($"/api/admin/organizations/{first}/invoices/{invoiceId}/pdf");
        using var elsewhere = await admin.GetAsync($"/api/admin/organizations/{second}/invoices/{invoiceId}/pdf");
        var planReader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);
        using var forbidden = await planReader.GetAsync($"/api/admin/organizations/{first}/invoices/{invoiceId}/pdf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal(HttpStatusCode.NotFound, elsewhere.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Ledger_ListsInvoicesAndPayments_WithWhatIsStillOwed()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var id = await CreateAsync(admin, planId, "Ledger Co", NewEmail());

        var before = await LedgerAsync(admin, id, new { });
        var invoice = Assert.Single(before.GetProperty("items").EnumerateArray());
        var total = invoice.GetProperty("invoiced").GetDecimal();
        Assert.Equal("Invoice", invoice.GetProperty("type").GetString());
        Assert.Equal(total, before.GetProperty("totalInvoiced").GetDecimal());
        Assert.Equal(0m, before.GetProperty("totalPaid").GetDecimal());
        Assert.Equal(total, before.GetProperty("balanceOwed").GetDecimal());

        await PayAsync(id, invoice.GetProperty("invoiceId").GetGuid(), total);

        var after = await LedgerAsync(admin, id, new { });
        var items = after.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["Invoice", "Payment"], items.Select(item => item.GetProperty("type").GetString()));
        Assert.Equal(0m, items[1].GetProperty("balanceOwed").GetDecimal());
        Assert.Equal(total, after.GetProperty("totalPaid").GetDecimal());
        Assert.Equal(0m, after.GetProperty("balanceOwed").GetDecimal());
        Assert.StartsWith("Payment by", items[1].GetProperty("what").GetString());

        var payments = await LedgerAsync(admin, id, new { filters = new { type = "payment" } });
        Assert.Single(payments.GetProperty("items").EnumerateArray());
        Assert.Equal(0m, payments.GetProperty("balanceOwed").GetDecimal() - after.GetProperty("balanceOwed").GetDecimal());
        var tomorrow = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");
        Assert.Empty((await LedgerAsync(admin, id, new { filters = new { from = tomorrow } })).GetProperty("items").EnumerateArray());
        Assert.Single((await LedgerAsync(admin, id, new { searchTerm = "payment by" })).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Ledger_StopsCountingAnUnpaidInvoiceThatWasCancelled()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var id = await CreateAsync(admin, planId, "Cancelled Co", NewEmail());
        var invoiceId = (await InvoicesAsync(admin, id, new { }))[0].GetProperty("id").GetGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.Id == invoiceId);
            invoice.Status = InvoiceStatus.Cancelled;
            invoice.CancelledAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
        }

        var ledger = await LedgerAsync(admin, id, new { });

        var items = ledger.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["Invoice", "Closed"], items.Select(item => item.GetProperty("type").GetString()));
        Assert.Equal(0m, ledger.GetProperty("totalInvoiced").GetDecimal());
        Assert.Equal(0m, ledger.GetProperty("balanceOwed").GetDecimal());
    }

    [Fact]
    public async Task Invoice_OfAnotherOrganization_IsNotFound()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var first = await CreateAsync(admin, planId, "First Co", NewEmail());
        var second = await CreateAsync(admin, planId, "Second Co", NewEmail());
        var invoiceId = (await InvoicesAsync(admin, first, new { }))[0].GetProperty("id").GetGuid();

        using var response = await admin.GetAsync($"/api/admin/organizations/{second}/invoices/{invoiceId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OwnerEmail_SaysWhetherItIsFree_AnOrganizationUser_OrAnAdmin()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var ownerEmail = NewEmail();
        await CreateAsync(admin, planId, "Owned Co", ownerEmail);

        var free = await GetAsync(admin, $"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(NewEmail())}");
        var user = await GetAsync(admin, $"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(ownerEmail.ToUpperInvariant())}");
        var adminEmail = await GetAsync(admin, $"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(TestSettings.AdminEmail)}");

        Assert.Equal("Free", free.GetProperty("status").GetString());
        Assert.Equal("OrganizationUser", user.GetProperty("status").GetString());
        Assert.Equal("Ayesha", user.GetProperty("firstName").GetString());
        Assert.Equal(1, user.GetProperty("ownedOrganizations").GetInt32());
        Assert.Equal("Admin", adminEmail.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Endpoints_NeedTheirPermissions()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var id = await CreateAsync(admin, planId, "Guarded Co", NewEmail());
        var planReader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.OrganizationsRead);

        using var list = await planReader.PostAsJsonAsync("/api/admin/organizations/list", new { });
        using var page = await planReader.GetAsync($"/api/admin/organizations/{id}");
        using var invoices = await planReader.PostAsJsonAsync($"/api/admin/organizations/{id}/invoices/list", new { });
        using var ledger = await planReader.PostAsJsonAsync($"/api/admin/organizations/{id}/ledger/list", new { });
        using var readerPage = await reader.GetAsync($"/api/admin/organizations/{id}");
        using var readerOwnerCheck = await reader.GetAsync($"/api/admin/organizations/owner-email?email={Uri.EscapeDataString(NewEmail())}");

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, invoices.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ledger.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readerPage.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerOwnerCheck.StatusCode);
    }

    private static async Task<Guid> CreateAsync(HttpClient admin, Guid planId, string name, string ownerEmail, object[]? extras = null)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name, ownerEmail, extras));
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient admin, object request)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations/list", request);
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("items").EnumerateArray().ToList();
    }

    private static async Task<List<JsonElement>> InvoicesAsync(HttpClient admin, Guid organizationId, object request)
    {
        using var response = await admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/invoices/list", request);
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("items").EnumerateArray().ToList();
    }

    private static async Task<JsonElement> LedgerAsync(HttpClient admin, Guid organizationId, object request)
    {
        using var response = await admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/ledger/list", request);
        response.EnsureSuccessStatusCode();
        return await DataAsync(response);
    }

    private async Task PayAsync(Guid organizationId, Guid invoiceId, decimal amount)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await context.BillingInvoices.IgnoreQueryFilters().SingleAsync(item => item.Id == invoiceId);
        var cash = await context.BillingGateways.SingleAsync(gateway => gateway.IsCash);
        invoice.Status = InvoiceStatus.Paid;
        invoice.PaidAt = DateTime.UtcNow;
        context.BillingInvoicePayments.Add(new BillingInvoicePayment
        {
            Id = Guid.NewGuid(),
            TenantId = organizationId,
            BillingInvoiceId = invoiceId,
            BillingGatewayId = cash.Id,
            Amount = amount,
            Currency = invoice.Currency,
            Status = PaymentStatus.Succeeded,
            CreatedAt = DateTime.UtcNow,
            PaidAt = DateTime.UtcNow,
            ExternalPaymentId = "CASH-1"
        });
        await context.SaveChangesAsync();
    }

    private static async Task<JsonElement> GetAsync(HttpClient admin, string url)
    {
        using var response = await admin.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await DataAsync(response);
    }
}

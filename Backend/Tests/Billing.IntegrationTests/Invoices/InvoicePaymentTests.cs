using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Invoices.InvoiceStructureTests;

namespace Billing.IntegrationTests.Invoices;

[Collection(ApiCollection.Name)]
public class InvoicePaymentTests
{
    private readonly BillingApiFactory _factory;

    public InvoicePaymentTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ACashPayment_WithoutAReceiptNumber_IsSaved()
    {
        var invoice = await SeedInvoiceAsync();

        await SaveAsync(await PaymentAsync(invoice, BillingGateways.Cash, PaymentStatus.Succeeded, externalId: null));
    }

    [Fact]
    public async Task AZeroPayment_IsAllowed_ButANegativeOneIsRefused()
    {
        var invoice = await SeedInvoiceAsync();
        await SaveAsync(await PaymentAsync(invoice, BillingGateways.Cash, PaymentStatus.Succeeded, amount: 0m));

        var negative = await PaymentAsync(await SeedInvoiceAsync(), BillingGateways.Cash, PaymentStatus.Failed, amount: -1m);
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(negative));
    }

    [Fact]
    public async Task AnInvoice_HasAtMostOneSucceededPayment()
    {
        var invoice = await SeedInvoiceAsync();
        await SaveAsync(await PaymentAsync(invoice, BillingGateways.Stripe, PaymentStatus.Failed));
        await SaveAsync(await PaymentAsync(invoice, BillingGateways.Stripe, PaymentStatus.Succeeded));

        var second = await PaymentAsync(invoice, BillingGateways.Cash, PaymentStatus.Succeeded);
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(second));
    }

    [Fact]
    public async Task AReference_IsUniquePerGateway()
    {
        var reference = $"ref-{Guid.NewGuid():N}";
        await SaveAsync(await PaymentAsync(await SeedInvoiceAsync(), BillingGateways.Stripe, PaymentStatus.Succeeded, reference));
        await SaveAsync(await PaymentAsync(await SeedInvoiceAsync(), BillingGateways.Cash, PaymentStatus.Succeeded, reference));

        var duplicate = await PaymentAsync(await SeedInvoiceAsync(), BillingGateways.Stripe, PaymentStatus.Succeeded, reference);
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(duplicate));
    }

    [Fact]
    public async Task InvoiceNumberCounters_AreOnePerYear()
    {
        var year = 3000 + Random.Shared.Next(1000);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.InvoiceNumberCounters.Add(new InvoiceNumberCounter { Year = year, LastNumber = 1 });
            await context.SaveChangesAsync();
        }

        using var second = _factory.Services.CreateScope();
        var secondContext = second.ServiceProvider.GetRequiredService<AppDbContext>();
        secondContext.InvoiceNumberCounters.Add(new InvoiceNumberCounter { Year = year, LastNumber = 2 });
        await Assert.ThrowsAsync<DbUpdateException>(() => secondContext.SaveChangesAsync());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(7, true)]
    [InlineData(0, false)]
    [InlineData(8, false)]
    public async Task AnExtension_MovesTheDueDateByOneToSevenDays(int days, bool allowed)
    {
        var invoice = await SeedInvoiceAsync();
        var extension = Extension(invoice, days);

        if (allowed)
            await SaveAsync(extension);
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(extension));
    }

    [Fact]
    public async Task ASubscriptionPeriod_IsExtendedOnlyOnce_EvenAcrossReplacementInvoices()
    {
        var invoice = await SeedInvoiceAsync();
        await SaveAsync(Extension(invoice, 3));

        var replacement = InvoiceStructureTests.NewInvoice(
            new TenantSubscription { Id = invoice.TenantSubscriptionId, TenantId = invoice.TenantId,
                BillingPlanVersionId = invoice.BillingPlanVersionId!.Value, BillingPlanPriceId = invoice.BillingPlanPriceId!.Value,
                BillingPlanPrice = new BillingPlanPrice { BillingGatewayId = invoice.BillingGatewayId!.Value } },
            InvoiceKind.Renewal);
        replacement.ReplacesInvoiceId = invoice.Id;
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices.IgnoreQueryFilters()
                .Where(item => item.Id == invoice.Id).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, InvoiceStatus.Cancelled));
        await SaveAsync(replacement);

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(Extension(replacement, 2)));
    }

    [Fact]
    public async Task AnExtension_NeedsAReason()
    {
        var extension = Extension(await SeedInvoiceAsync(), 3);
        extension.Reason = "  ";

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(extension));
    }

    private static InvoiceDueDateExtension Extension(BillingInvoice invoice, int days) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = invoice.TenantId,
        BillingInvoiceId = invoice.Id,
        TenantSubscriptionId = invoice.TenantSubscriptionId,
        PeriodStart = invoice.PeriodStart,
        OldDueOn = invoice.DueOn,
        NewDueOn = invoice.DueOn.AddDays(days),
        Reason = "Customer asked for more time",
        ExtendedBy = Guid.NewGuid(),
        ExtendedAt = DateTime.UtcNow
    };

    private async Task<BillingInvoicePayment> PaymentAsync(
        BillingInvoice invoice, string gatewayCode, PaymentStatus status, string? externalId = null, decimal amount = 5000m)
    {
        using var scope = _factory.Services.CreateScope();
        var gateway = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingGateways
            .SingleAsync(entity => entity.Code == gatewayCode);
        return new BillingInvoicePayment
        {
            Id = Guid.NewGuid(),
            TenantId = invoice.TenantId,
            BillingInvoiceId = invoice.Id,
            BillingGatewayId = gateway.Id,
            Amount = amount,
            Currency = Currency.PKR,
            Status = status,
            CreatedAt = DateTime.UtcNow,
            ExternalPaymentId = externalId
        };
    }

    private async Task<BillingInvoice> SeedInvoiceAsync()
    {
        var invoice = NewInvoice(await SeedSubscriptionAsync(_factory), InvoiceKind.Renewal);
        await SaveAsync(invoice);
        return invoice;
    }

    private async Task SaveAsync<TEntity>(TEntity entity) where TEntity : class
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Add(entity);
        await context.SaveChangesAsync();
    }
}

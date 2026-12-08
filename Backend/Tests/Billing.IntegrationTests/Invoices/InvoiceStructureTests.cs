using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Invoices;

[Collection(ApiCollection.Name)]
public class InvoiceStructureTests
{
    private readonly BillingApiFactory _factory;

    public InvoiceStructureTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ARenewalInvoice_WithLines_IsSaved_AndKeepsItsCopiedDetails()
    {
        var subscription = await SeedSubscriptionAsync();
        var invoice = NewInvoice(subscription, InvoiceKind.Renewal, dueOn: new DateOnly(2027, 1, 1));
        invoice.Lines =
        [
            Line(subscription.TenantId, InvoiceLineType.Plan, 1, 5000m, 0),
            Line(subscription.TenantId, InvoiceLineType.ExtraUnits, 5, 300m, 1, Applications.SuitesId, ApplicationFeatures.SuitesUsersId)
        ];
        invoice.Total = 6500m;

        await SaveAsync(invoice);

        using var scope = _factory.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingInvoices
            .IgnoreQueryFilters().Include(entity => entity.Lines).SingleAsync(entity => entity.Id == invoice.Id);
        Assert.Equal("Acme Ltd", saved.PayerName);
        Assert.Equal(new DateOnly(2027, 1, 1), saved.DueOn);
        Assert.Equal(2, saved.Lines.Count);
    }

    [Theory]
    [InlineData(InvoiceKind.Renewal, false)]
    [InlineData(InvoiceKind.First, true)]
    [InlineData(InvoiceKind.Extras, true)]
    public async Task DueDate_IsRequiredOnRenewals_AndRefusedOnOtherKinds(InvoiceKind kind, bool withDueDate)
    {
        var subscription = await SeedSubscriptionAsync();
        var invoice = NewInvoice(subscription, kind, withDueDate ? new DateOnly(2027, 1, 1) : null);

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(invoice));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AManualInvoice_MayHaveAPlanOrNone(bool withPlan)
    {
        var subscription = await SeedSubscriptionAsync();
        var invoice = NewInvoice(subscription, InvoiceKind.Manual, null);
        if (!withPlan)
        {
            invoice.BillingPlanVersionId = null;
            invoice.BillingPlanPriceId = null;
        }

        await SaveAsync(invoice);
    }

    [Theory]
    [InlineData(InvoiceKind.First)]
    [InlineData(InvoiceKind.Extras)]
    [InlineData(InvoiceKind.PlanChange)]
    public async Task OtherKinds_WithoutAPlan_AreRefused(InvoiceKind kind)
    {
        var subscription = await SeedSubscriptionAsync();
        var invoice = NewInvoice(subscription, kind, null);
        invoice.BillingPlanVersionId = null;
        invoice.BillingPlanPriceId = null;

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(invoice));
    }

    [Fact]
    public async Task APlanVersionWithoutItsPrice_IsRefused()
    {
        var subscription = await SeedSubscriptionAsync();
        var invoice = NewInvoice(subscription, InvoiceKind.Manual, null);
        invoice.BillingPlanPriceId = null;

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(invoice));
    }

    [Fact]
    public async Task ALineWhoseTotalIsNotQuantityTimesUnit_IsRefused()
    {
        var subscription = await SeedSubscriptionAsync();
        var invoice = NewInvoice(subscription, InvoiceKind.First, null);
        var line = Line(subscription.TenantId, InvoiceLineType.Plan, 2, 100m, 0);
        line.LineTotal = 150m;
        invoice.Lines = [line];

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(invoice));
    }

    [Fact]
    public async Task AnInvoice_CanBeReplacedOnlyOnce()
    {
        var subscription = await SeedSubscriptionAsync();
        var original = NewInvoice(subscription, InvoiceKind.Renewal, new DateOnly(2027, 1, 1));
        await SaveAsync(original);

        var replacement = NewInvoice(subscription, InvoiceKind.Renewal, original.DueOn);
        replacement.ReplacesInvoiceId = original.Id;
        await SaveAsync(replacement);

        var second = NewInvoice(subscription, InvoiceKind.Renewal, original.DueOn);
        second.ReplacesInvoiceId = original.Id;
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(second));
    }

    [Fact]
    public async Task InvoiceNumbers_AreUnique()
    {
        var subscription = await SeedSubscriptionAsync();
        var first = NewInvoice(subscription, InvoiceKind.First, null);
        await SaveAsync(first);

        var duplicate = NewInvoice(subscription, InvoiceKind.First, null);
        duplicate.Number = first.Number;
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(duplicate));
    }

    [Fact]
    public async Task AnOrganization_AndTheCompany_CanHaveAnAddress()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var address = new Address { Id = Guid.NewGuid(), Line1 = "1 Main Street", City = "Lahore" };
        context.CompanyProfiles.Add(new CompanyProfile { Id = Guid.NewGuid(), Name = "Our company", Address = address });

        await context.SaveChangesAsync();
    }

    private static BillingInvoice NewInvoice(TenantSubscription subscription, InvoiceKind kind, DateOnly? dueOn) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        TenantSubscriptionId = subscription.Id,
        BillingPlanVersionId = subscription.BillingPlanVersionId,
        BillingPlanPriceId = subscription.BillingPlanPriceId,
        Number = $"INV-TEST-{Guid.NewGuid():N}",
        Kind = kind,
        Status = InvoiceStatus.Open,
        Currency = Currency.PKR,
        PlanNameSnapshot = "Business",
        VersionNumberSnapshot = 1,
        SellerName = "Our company",
        SellerAddress = "1 Main Street, Lahore",
        PayerName = "Acme Ltd",
        PayerAddress = "2 Market Road, Karachi",
        PayerEmail = "billing@acme.test",
        PeriodStart = new DateOnly(2027, 1, 1),
        PeriodEnd = new DateOnly(2027, 2, 1),
        IssuedAt = DateTime.UtcNow,
        DueOn = dueOn
    };

    private static BillingInvoiceLine Line(
        Guid tenantId, InvoiceLineType type, int quantity, decimal unitAmount, int sortOrder,
        Guid? applicationId = null, Guid? featureId = null) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        LineType = type,
        ApplicationId = applicationId,
        ApplicationFeatureId = featureId,
        Description = type.ToString(),
        Quantity = quantity,
        UnitAmount = unitAmount,
        LineTotal = quantity * unitAmount,
        SortOrder = sortOrder
    };

    private async Task SaveAsync(BillingInvoice invoice)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.BillingInvoices.Add(invoice);
        await context.SaveChangesAsync();
    }

    private async Task<TenantSubscription> SeedSubscriptionAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var region = new BillingRegion { Id = Guid.NewGuid(), Code = $"R{Guid.NewGuid():N}"[..10], Name = "Test", Currency = Currency.PKR };
        var price = new BillingPlanPrice { Id = Guid.NewGuid(), Region = region, Currency = Currency.PKR, Amount = 5000m, CreatedAt = DateTime.UtcNow };
        var version = new BillingPlanVersion { Id = Guid.NewGuid(), VersionNumber = 1, CreatedAt = DateTime.UtcNow, Prices = [price] };
        context.BillingPlans.Add(new BillingPlan
        {
            Id = Guid.NewGuid(),
            Code = $"plan-{Guid.NewGuid():N}",
            Name = "Business",
            CreatedAt = DateTime.UtcNow,
            Versions = [version]
        });
        var subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            BillingPlanVersionId = version.Id,
            BillingPlanPriceId = price.Id,
            Status = SubscriptionStatus.Active,
            StartedAt = DateTime.UtcNow,
            CurrentPeriodStart = DateTime.UtcNow,
            CurrentPeriodEnd = DateTime.UtcNow.AddMonths(1),
            CreatedAt = DateTime.UtcNow
        };
        context.TenantSubscriptions.Add(subscription);
        await context.SaveChangesAsync();
        return subscription;
    }
}

using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Invoices.InvoiceStructureTests;

namespace Billing.IntegrationTests.Subscriptions;

[Collection(ApiCollection.Name)]
public class SubscriptionTests
{
    private readonly BillingApiFactory _factory;

    public SubscriptionTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(SubscriptionStatus.Trialing, true)]
    [InlineData(SubscriptionStatus.Pending, true)]
    [InlineData(SubscriptionStatus.Grace, true)]
    [InlineData(SubscriptionStatus.Active, true)]
    [InlineData(SubscriptionStatus.Cancelled, false)]
    [InlineData(SubscriptionStatus.Renewed, false)]
    public async Task OnlyLiveStatuses_CanBeCurrent(SubscriptionStatus status, bool allowed)
    {
        var subscription = await SeedSubscriptionAsync(_factory);

        var save = () => UpdateSubscriptionAsync(subscription.Id, entity =>
        {
            entity.Status = status;
            entity.CancellationReason = status == SubscriptionStatus.Cancelled ? SubscriptionCancellationReason.NotPaid : null;
            entity.IsCurrent = true;
        });

        if (allowed)
            await save();
        else
            await Assert.ThrowsAsync<DbUpdateException>(save);
    }

    [Theory]
    [InlineData(SubscriptionStatus.Cancelled, SubscriptionCancellationReason.PlanChanged, true)]
    [InlineData(SubscriptionStatus.Cancelled, null, false)]
    [InlineData(SubscriptionStatus.Pending, SubscriptionCancellationReason.NotPaid, false)]
    public async Task ACancellationReason_IsSetExactlyWhenCancelled(SubscriptionStatus status, SubscriptionCancellationReason? reason, bool allowed)
    {
        var subscription = await SeedSubscriptionAsync(_factory);

        var save = () => UpdateSubscriptionAsync(subscription.Id, entity =>
        {
            entity.Status = status;
            entity.CancellationReason = reason;
            entity.IsCurrent = false;
        });

        if (allowed)
            await save();
        else
            await Assert.ThrowsAsync<DbUpdateException>(save);
    }

    [Fact]
    public async Task APeriod_MustEndAfterItStarts()
    {
        var subscription = await SeedSubscriptionAsync(_factory);

        await Assert.ThrowsAsync<DbUpdateException>(() => UpdateSubscriptionAsync(subscription.Id,
            entity => entity.CurrentPeriodEnd = entity.CurrentPeriodStart));
    }

    [Theory]
    [InlineData(false, null, null, true)]
    [InlineData(true, true, "Customer asked by phone", true)]
    [InlineData(true, true, "  ", false)]
    [InlineData(true, false, "Customer asked by phone", false)]
    public async Task AnAdminPlanChange_NeedsTheAdminAndAReason(bool byAdmin, bool? withAdmin, string? reason, bool allowed)
    {
        var from = await SeedSubscriptionAsync(_factory);
        var to = await SeedSubscriptionAsync(_factory);
        var change = new TenantSubscriptionChange
        {
            Id = Guid.NewGuid(),
            TenantId = from.TenantId,
            FromSubscriptionId = from.Id,
            ToSubscriptionId = to.Id,
            TargetPlanVersionId = to.BillingPlanVersionId,
            TargetPlanPriceId = to.BillingPlanPriceId,
            Currency = Currency.PKR,
            ChangedByAdmin = byAdmin,
            ChangedBy = withAdmin == true ? Guid.NewGuid() : null,
            Reason = reason,
            CreatedAt = DateTime.UtcNow
        };

        if (allowed)
            await AddAsync(change);
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(change));
    }

    [Theory]
    [InlineData(150, true)]
    [InlineData(0, false)]
    public async Task ABalanceEntry_HasANonZeroAmount(int amount, bool allowed)
    {
        var entry = new CustomerBalanceEntry
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Amount = amount,
            Currency = Currency.PKR,
            Description = "Unused days of Starter",
            CreatedAt = DateTime.UtcNow
        };

        if (allowed)
            await AddAsync(entry);
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(entry));
    }

    [Theory]
    [InlineData(-500, InvoiceLineType.Credit, true)]
    [InlineData(500, InvoiceLineType.Credit, false)]
    [InlineData(-500, InvoiceLineType.Plan, false)]
    public async Task OnlyCreditLines_AreNegative(int unitAmount, InvoiceLineType type, bool allowed)
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var invoice = NewInvoice(subscription, InvoiceKind.PlanChange);
        invoice.Lines =
        [
            new BillingInvoiceLine
            {
                Id = Guid.NewGuid(), TenantId = invoice.TenantId, LineType = InvoiceLineType.Plan,
                Description = "Plan", Quantity = 1, UnitAmount = 5000m, LineTotal = 5000m, SortOrder = 0
            },
            new BillingInvoiceLine
            {
                Id = Guid.NewGuid(), TenantId = invoice.TenantId, LineType = type,
                Description = "Second line", Quantity = 1, UnitAmount = unitAmount, LineTotal = unitAmount, SortOrder = 1
            }
        ];
        invoice.Total = 5000m + unitAmount;

        if (allowed)
            await AddAsync(invoice);
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(invoice));
    }

    [Theory]
    [InlineData(365, true)]
    [InlineData(366, false)]
    [InlineData(-1, false)]
    public async Task TrialDays_AreBetweenZeroAnd365(int days, bool allowed)
    {
        var subscription = await SeedSubscriptionAsync(_factory);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var version = await context.BillingPlanVersions.SingleAsync(entity => entity.Id == subscription.BillingPlanVersionId);
        version.TrialDays = days;

        if (allowed)
            await context.SaveChangesAsync();
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    private async Task UpdateSubscriptionAsync(Guid id, Action<TenantSubscription> change)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(entity => entity.Id == id);
        change(subscription);
        await context.SaveChangesAsync();
    }

    private async Task AddAsync<TEntity>(TEntity entity) where TEntity : class
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Add(entity);
        await context.SaveChangesAsync();
    }
}

using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class PlanPriceStructureTests
{
    private readonly BillingApiFactory _factory;

    public PlanPriceStructureTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ARegion_CanHaveOnePricePerGateway_WithItsOwnExtras()
    {
        var subscription = await InvoiceStructureTests.SeedSubscriptionAsync(_factory);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cash = await context.BillingPlanPrices.SingleAsync(price => price.Id == subscription.BillingPlanPriceId);
        var feature = await AddUsersFeatureAsync(context, cash.BillingPlanVersionId);
        var online = NewPrice(cash, await GatewayIdAsync(context, BillingGateways.Polar), 5500m);
        online.FeatureExtras = [new BillingPlanPriceFeatureExtra { Id = Guid.NewGuid(), BillingPlanFeatureId = feature.Id, ExtraUnitAmount = 300m }];
        context.BillingPlanPriceFeatureExtras.Add(new BillingPlanPriceFeatureExtra
        {
            Id = Guid.NewGuid(), BillingPlanPriceId = cash.Id, BillingPlanFeatureId = feature.Id, ExtraUnitAmount = 280m
        });
        context.BillingPlanPrices.Add(online);
        await context.SaveChangesAsync();

        var extras = await context.BillingPlanPrices
            .Where(price => price.BillingPlanVersionId == cash.BillingPlanVersionId)
            .Select(price => new { price.Amount, Extra = price.FeatureExtras.Single().ExtraUnitAmount })
            .OrderBy(price => price.Amount)
            .ToListAsync();
        Assert.Equal([5000m, 5500m], extras.Select(price => price.Amount));
        Assert.Equal([280m, 300m], extras.Select(price => price.Extra));
    }

    [Fact]
    public async Task ASecondActivePrice_ForTheSameRegionAndGateway_IsRefused()
    {
        var subscription = await InvoiceStructureTests.SeedSubscriptionAsync(_factory);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cash = await context.BillingPlanPrices.SingleAsync(price => price.Id == subscription.BillingPlanPriceId);
        context.BillingPlanPrices.Add(NewPrice(cash, cash.BillingGatewayId, 4000m));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task APlanSavedFromAStaleCopy_IsRefused()
    {
        var subscription = await InvoiceStructureTests.SeedSubscriptionAsync(_factory);
        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();
        var firstContext = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondContext = second.ServiceProvider.GetRequiredService<AppDbContext>();
        var planId = await firstContext.BillingPlanVersions
            .Where(version => version.Id == subscription.BillingPlanVersionId).Select(version => version.BillingPlanId).SingleAsync();
        var mine = await firstContext.BillingPlans.SingleAsync(plan => plan.Id == planId);
        var theirs = await secondContext.BillingPlans.SingleAsync(plan => plan.Id == planId);

        theirs.Name = $"Business Plus {Guid.NewGuid():N}";
        await secondContext.SaveChangesAsync();
        mine.Name = $"Business Max {Guid.NewGuid():N}";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => firstContext.SaveChangesAsync());
    }

    [Fact]
    public async Task ACancelledSubscription_KeepsItsReason_AndCannotBeCurrent()
    {
        var subscription = await InvoiceStructureTests.SeedSubscriptionAsync(_factory);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(entity => entity.Id == subscription.Id);
        saved.Status = SubscriptionStatus.Cancelled;
        saved.CancellationReason = SubscriptionCancellationReason.StoppedByAdmin;
        saved.CancelledAt = DateTime.UtcNow;
        saved.StatusReason = "Plan switched off";
        await context.SaveChangesAsync();

        saved.IsCurrent = true;
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    private static BillingPlanPrice NewPrice(BillingPlanPrice like, Guid gatewayId, decimal amount) => new()
    {
        Id = Guid.NewGuid(),
        BillingPlanVersionId = like.BillingPlanVersionId,
        BillingRegionId = like.BillingRegionId,
        BillingGatewayId = gatewayId,
        Currency = like.Currency,
        Amount = amount,
        CreatedAt = DateTime.UtcNow
    };

    private static Task<Guid> GatewayIdAsync(AppDbContext context, string code)
        => context.BillingGateways.Where(gateway => gateway.Code == code).Select(gateway => gateway.Id).SingleAsync();

    private static async Task<BillingPlanFeature> AddUsersFeatureAsync(AppDbContext context, Guid versionId)
    {
        var application = await context.Applications.FirstAsync();
        var applicationFeature = await context.ApplicationFeatures.FirstAsync(feature => feature.ApplicationId == application.Id);
        var feature = new BillingPlanFeature
        {
            Id = Guid.NewGuid(), ApplicationId = application.Id, ApplicationFeatureId = applicationFeature.Id,
            IsEnabled = true, Quantity = 20, MaxAdditionalQuantity = 10
        };
        context.BillingPlanApplications.Add(new BillingPlanApplication
        {
            Id = Guid.NewGuid(), BillingPlanVersionId = versionId, ApplicationId = application.Id, Features = [feature]
        });
        await context.SaveChangesAsync();
        return feature;
    }
}

using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Invoices.InvoiceStructureTests;

namespace Billing.IntegrationTests.Subscriptions;

[Collection(ApiCollection.Name)]
public class SubscriptionSnapshotTests
{
    private readonly BillingApiFactory _factory;

    public SubscriptionSnapshotTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AFullCopy_SavesAndReadsBack()
    {
        var snapshot = await SeedSnapshotAsync();

        using var scope = _factory.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions
            .IgnoreQueryFilters()
            .Include(entity => entity.PlanPrice!).ThenInclude(price => price.FeatureExtras)
            .Include(entity => entity.PlanApplications).ThenInclude(planApplication => planApplication.Features)
            .SingleAsync(entity => entity.Id == snapshot.Subscription.Id);

        Assert.Equal(5000m, saved.PlanPrice!.Amount);
        Assert.Equal(BillingInterval.Monthly, saved.PlanPrice.Interval);
        Assert.Equal(300m, Assert.Single(saved.PlanPrice.FeatureExtras).ExtraUnitAmount);
        Assert.Equal(2, saved.PlanApplications.Count);
        Assert.False(saved.PlanApplications.Single(entity => entity.ApplicationId == Applications.TimeLinksId).Features.Single().IsEnabled);
    }

    [Fact]
    public async Task ASecondPriceRow_IsRefused()
    {
        var snapshot = await SeedSnapshotAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(NewPrice(snapshot.Subscription, snapshot.RegionId)));
    }

    [Fact]
    public async Task TheSameApplicationTwice_IsRefused()
    {
        var snapshot = await SeedSnapshotAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(NewApplication(snapshot.Subscription, Applications.SuitesId)));
    }

    [Fact]
    public async Task TheSameFeatureTwice_IsRefused()
    {
        var snapshot = await SeedSnapshotAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddAsync(NewFeature(snapshot.SuitesApplication, ApplicationFeatures.SuitesUsersId, isEnabled: true)));
    }

    [Fact]
    public async Task AFeature_UnderAnotherApplication_IsRefused()
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var suites = NewApplication(subscription, Applications.SuitesId);
        await AddAsync(suites);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddAsync(NewFeature(suites, ApplicationFeatures.TimeLinksUsersId, isEnabled: true)));
    }

    [Theory]
    [InlineData(true, 20, 10, 5, false, true)]
    [InlineData(true, null, 0, 1, false, true)]
    [InlineData(false, null, 0, 1, false, true)]
    [InlineData(true, -1, 0, 1, false, false)]
    [InlineData(true, 20, 10, 0, false, false)]
    [InlineData(true, 20, 7, 5, false, false)]
    [InlineData(true, 20, -5, 5, false, false)]
    [InlineData(true, null, 0, 1, true, true)]
    [InlineData(true, 20, 0, 1, true, false)]
    [InlineData(true, null, 5, 5, true, false)]
    [InlineData(false, 20, 10, 5, false, false)]
    public async Task FeatureNumbers_FollowThePlanRules(bool isEnabled, int? quantity, int maxExtra, int step, bool isUnlimited, bool allowed)
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var suites = NewApplication(subscription, Applications.SuitesId);
        await AddAsync(suites);
        var feature = NewFeature(suites, ApplicationFeatures.SuitesUsersId, isEnabled);
        feature.IsUnlimited = isUnlimited;
        feature.Quantity = quantity;
        feature.MaxAdditionalQuantity = maxExtra;
        feature.AdditionalQuantityStep = step;

        if (allowed)
            await AddAsync(feature);
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(feature));
    }

    [Fact]
    public async Task ANegativePrice_IsRefused()
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var price = NewPrice(subscription, await RegionOfAsync(subscription));
        price.Amount = -1m;

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(price));
    }

    [Fact]
    public async Task AZeroPrice_IsAllowed()
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var price = NewPrice(subscription, await RegionOfAsync(subscription));
        price.Amount = 0m;

        await AddAsync(price);
    }

    [Fact]
    public async Task ARow_OfAnotherOrganization_IsRefused()
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var planApplication = NewApplication(subscription, Applications.SuitesId);
        planApplication.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(planApplication));
    }

    [Fact]
    public async Task AnExtra_PointingToAnotherSubscriptionsFeature_IsRefused()
    {
        var first = await SeedSnapshotAsync();
        var second = await SeedSnapshotAsync();
        var extra = NewExtra(first.Price, second.SuitesUsers, 300m);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(extra));
    }

    [Fact]
    public async Task ASecondExtra_ForOneFeature_IsRefused()
    {
        var snapshot = await SeedSnapshotAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(NewExtra(snapshot.Price, snapshot.SuitesUsers, 400m)));
    }

    [Fact]
    public async Task ANegativeExtraPrice_IsRefused()
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var price = NewPrice(subscription, await RegionOfAsync(subscription));
        var suites = NewApplication(subscription, Applications.SuitesId);
        var users = NewFeature(suites, ApplicationFeatures.SuitesUsersId, isEnabled: true);
        users.MaxAdditionalQuantity = 10;
        suites.Features = [users];
        await AddAsync(price, suites);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(NewExtra(price, users, -1m)));
    }

    [Fact]
    public async Task SnapshotRows_AreNeverDeleted()
    {
        var snapshot = await SeedSnapshotAsync();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.SubscriptionPlanFeatures.Remove(
            await context.SubscriptionPlanFeatures.IgnoreQueryFilters().SingleAsync(entity => entity.Id == snapshot.SuitesUsers.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
    }

    private record Snapshot(
        TenantSubscription Subscription,
        Guid RegionId,
        SubscriptionPlanPrice Price,
        SubscriptionPlanApplication SuitesApplication,
        SubscriptionPlanFeature SuitesUsers);

    private async Task<Snapshot> SeedSnapshotAsync()
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var regionId = await RegionOfAsync(subscription);
        var price = NewPrice(subscription, regionId);
        var suites = NewApplication(subscription, Applications.SuitesId);
        var suitesUsers = NewFeature(suites, ApplicationFeatures.SuitesUsersId, isEnabled: true);
        suitesUsers.Quantity = 20;
        suitesUsers.MaxAdditionalQuantity = 10;
        suitesUsers.AdditionalQuantityStep = 5;
        suitesUsers.SeatBillingModel = SeatBillingModel.PerSeat;
        suites.Features = [suitesUsers];
        var timeLinks = NewApplication(subscription, Applications.TimeLinksId);
        timeLinks.SortOrder = 1;
        timeLinks.Features = [NewFeature(timeLinks, ApplicationFeatures.TimeLinksUsersId, isEnabled: false)];
        price.FeatureExtras = [NewExtra(price, suitesUsers, 300m)];

        await AddAsync(price, suites, timeLinks);
        return new Snapshot(subscription, regionId, price, suites, suitesUsers);
    }

    private async Task<Guid> RegionOfAsync(TenantSubscription subscription)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanPrices
            .Where(entity => entity.Id == subscription.BillingPlanPriceId)
            .Select(entity => entity.BillingRegionId)
            .SingleAsync();
    }

    private static SubscriptionPlanPrice NewPrice(TenantSubscription subscription, Guid regionId) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        TenantSubscriptionId = subscription.Id,
        BillingRegionId = regionId,
        BillingGatewayId = subscription.BillingPlanPrice.BillingGatewayId,
        Currency = Currency.PKR,
        Amount = 5000m,
        Interval = BillingInterval.Monthly
    };

    private static SubscriptionPlanApplication NewApplication(TenantSubscription subscription, Guid applicationId) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        TenantSubscriptionId = subscription.Id,
        ApplicationId = applicationId
    };

    private static SubscriptionPlanFeature NewFeature(SubscriptionPlanApplication planApplication, Guid applicationFeatureId, bool isEnabled) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = planApplication.TenantId,
        TenantSubscriptionId = planApplication.TenantSubscriptionId,
        SubscriptionPlanApplicationId = planApplication.Id,
        ApplicationId = planApplication.ApplicationId,
        ApplicationFeatureId = applicationFeatureId,
        IsEnabled = isEnabled
    };

    private static SubscriptionPlanPriceFeatureExtra NewExtra(SubscriptionPlanPrice price, SubscriptionPlanFeature feature, decimal amount) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = price.TenantId,
        TenantSubscriptionId = price.TenantSubscriptionId,
        SubscriptionPlanPriceId = price.Id,
        SubscriptionPlanFeatureId = feature.Id,
        ExtraUnitAmount = amount
    };

    private async Task AddAsync(params object[] entities)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }
}

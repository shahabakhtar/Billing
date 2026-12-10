using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class PlanFeatureApplicationTests
{
    private readonly BillingApiFactory _factory;

    public PlanFeatureApplicationTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task PlanFeature_OfTheSameApplication_IsSaved()
    {
        var (planApplicationId, _) = await SeedTimeLinksPlanApplicationAndSuitesFeatureAsync();
        var timeLinksFeatureId = await SeedFeatureAsync(Applications.TimeLinksId);

        await SaveFeatureAsync(planApplicationId, Applications.TimeLinksId, timeLinksFeatureId);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await context.BillingPlanFeatures.AnyAsync(feature => feature.BillingPlanApplicationId == planApplicationId));
    }

    [Fact]
    public async Task PlanFeature_FromAnotherApplication_IsRefusedByTheDatabase()
    {
        var (planApplicationId, suitesFeatureId) = await SeedTimeLinksPlanApplicationAndSuitesFeatureAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveFeatureAsync(planApplicationId, Applications.TimeLinksId, suitesFeatureId));
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveFeatureAsync(planApplicationId, Applications.SuitesId, suitesFeatureId));
    }

    [Fact]
    public async Task EveryApplication_HasItsUsersFeatureSeeded()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var applicationsWithUsers = await context.ApplicationFeatures
            .Where(feature => feature.Code == ApplicationFeatures.UsersCode && feature.Kind == FeatureKind.Quota && feature.IsMandatory)
            .Select(feature => feature.ApplicationId)
            .ToListAsync();

        Assert.Equal(
            new[] { Applications.SuitesId, Applications.TimeLinksId, Applications.MattermostId }.Order(),
            applicationsWithUsers.Order());
    }

    [Fact]
    public async Task UsersFeature_WithMinimumAndExtrasInSteps_IsSaved()
    {
        var planApplicationId = await SeedPlanApplicationAsync(Applications.SuitesId);

        await SaveFeatureAsync(planApplicationId, Applications.SuitesId, ApplicationFeatures.SuitesUsersId, feature =>
        {
            feature.Quantity = 10;
            feature.MaxAdditionalQuantity = 10;
            feature.AdditionalQuantityStep = 2;
            feature.SeatBillingModel = SeatBillingModel.PerSeat;
        });
    }

    [Theory]
    [InlineData(null, 0, true)]
    [InlineData(10, 0, false)]
    [InlineData(null, 5, false)]
    public async Task AnUnlimitedFeature_HasNoQuantityAndNoExtras(int? quantity, int maxAdditional, bool allowed)
    {
        var (planApplicationId, _) = await SeedTimeLinksPlanApplicationAndSuitesFeatureAsync();
        var featureId = await SeedFeatureAsync(Applications.TimeLinksId);

        var save = () => SaveFeatureAsync(planApplicationId, Applications.TimeLinksId, featureId, feature =>
        {
            feature.IsUnlimited = true;
            feature.Quantity = quantity;
            feature.MaxAdditionalQuantity = maxAdditional;
            feature.AdditionalQuantityStep = 5;
        });

        if (allowed)
            await save();
        else
            await Assert.ThrowsAsync<DbUpdateException>(save);
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(10, 3)]
    [InlineData(-2, 1)]
    public async Task ExtrasThatAreNegativeOrNotAMultipleOfTheStep_AreRefusedByTheDatabase(int maxAdditional, int step)
    {
        var planApplicationId = await SeedPlanApplicationAsync(Applications.SuitesId);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveFeatureAsync(planApplicationId, Applications.SuitesId, ApplicationFeatures.SuitesUsersId, feature =>
            {
                feature.MaxAdditionalQuantity = maxAdditional;
                feature.AdditionalQuantityStep = step;
            }));
    }

    private async Task<(Guid PlanApplicationId, Guid SuitesFeatureId)> SeedTimeLinksPlanApplicationAndSuitesFeatureAsync()
    {
        var suitesFeatureId = await SeedFeatureAsync(Applications.SuitesId);
        return (await SeedPlanApplicationAsync(Applications.TimeLinksId), suitesFeatureId);
    }

    private async Task<Guid> SeedPlanApplicationAsync(Guid applicationId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var planApplication = new BillingPlanApplication { Id = Guid.NewGuid(), ApplicationId = applicationId };
        context.BillingPlans.Add(new BillingPlan
        {
            Id = Guid.NewGuid(),
            Code = $"plan-{Guid.NewGuid():N}",
            Name = $"Test plan {Guid.NewGuid():N}",
            CreatedAt = DateTime.UtcNow,
            Versions =
            [
                new BillingPlanVersion
                {
                    Id = Guid.NewGuid(),
                    VersionNumber = 1,
                    CreatedAt = DateTime.UtcNow,
                    Applications = [planApplication]
                }
            ]
        });
        await context.SaveChangesAsync();
        return planApplication.Id;
    }

    private async Task<Guid> SeedFeatureAsync(Guid applicationId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var feature = new ApplicationFeature
        {
            Id = Guid.NewGuid(),
            ApplicationId = applicationId,
            Code = $"feature-{Guid.NewGuid():N}",
            Name = "Projects",
            Kind = FeatureKind.Quota
        };
        context.ApplicationFeatures.Add(feature);
        await context.SaveChangesAsync();
        return feature.Id;
    }

    private async Task SaveFeatureAsync(
        Guid planApplicationId, Guid applicationId, Guid applicationFeatureId, Action<BillingPlanFeature>? configure = null)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var feature = new BillingPlanFeature
        {
            Id = Guid.NewGuid(),
            BillingPlanApplicationId = planApplicationId,
            ApplicationId = applicationId,
            ApplicationFeatureId = applicationFeatureId,
            IsEnabled = true,
            Quantity = 10
        };
        configure?.Invoke(feature);
        context.BillingPlanFeatures.Add(feature);
        await context.SaveChangesAsync();
    }
}

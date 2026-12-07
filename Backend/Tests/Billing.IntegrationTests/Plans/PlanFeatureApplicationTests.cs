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

    private async Task<(Guid PlanApplicationId, Guid SuitesFeatureId)> SeedTimeLinksPlanApplicationAndSuitesFeatureAsync()
    {
        var suitesFeatureId = await SeedFeatureAsync(Applications.SuitesId);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var planApplication = new BillingPlanApplication { Id = Guid.NewGuid(), ApplicationId = Applications.TimeLinksId };
        context.BillingPlans.Add(new BillingPlan
        {
            Id = Guid.NewGuid(),
            Code = $"plan-{Guid.NewGuid():N}",
            Name = "Test plan",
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
        return (planApplication.Id, suitesFeatureId);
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

    private async Task SaveFeatureAsync(Guid planApplicationId, Guid applicationId, Guid applicationFeatureId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.BillingPlanFeatures.Add(new BillingPlanFeature
        {
            Id = Guid.NewGuid(),
            BillingPlanApplicationId = planApplicationId,
            ApplicationId = applicationId,
            ApplicationFeatureId = applicationFeatureId,
            IsEnabled = true,
            Quantity = 10
        });
        await context.SaveChangesAsync();
    }
}

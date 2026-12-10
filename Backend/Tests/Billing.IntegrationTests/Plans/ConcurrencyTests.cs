using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class ConcurrencyTests
{
    private readonly BillingApiFactory _factory;

    public ConcurrencyTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SecondSaveOfAStaleRow_IsRefused()
    {
        var versionId = await SeedPlanVersionAsync();

        using var firstScope = _factory.Services.CreateScope();
        using var secondScope = _factory.Services.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var second = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var firstCopy = await first.BillingPlanVersions.SingleAsync(version => version.Id == versionId);
        var secondCopy = await second.BillingPlanVersions.SingleAsync(version => version.Id == versionId);

        firstCopy.TrialDays = 14;
        await first.SaveChangesAsync();

        secondCopy.TrialDays = 30;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        using var checkScope = _factory.Services.CreateScope();
        var check = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(14, (await check.BillingPlanVersions.SingleAsync(version => version.Id == versionId)).TrialDays);
    }

    [Fact]
    public async Task VersionChanges_OnEverySave()
    {
        var versionId = await SeedPlanVersionAsync();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var version = await context.BillingPlanVersions.SingleAsync(entity => entity.Id == versionId);
        var before = version.Version;

        version.TrialDays = 7;
        await context.SaveChangesAsync();

        Assert.NotEqual(0u, before);
        Assert.NotEqual(before, version.Version);
    }

    private async Task<Guid> SeedPlanVersionAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var version = new BillingPlanVersion { Id = Guid.NewGuid(), VersionNumber = 1, CreatedAt = DateTime.UtcNow };
        context.BillingPlans.Add(new BillingPlan
        {
            Id = Guid.NewGuid(),
            Code = $"plan-{Guid.NewGuid():N}",
            Name = $"Concurrency plan {Guid.NewGuid():N}",
            CreatedAt = DateTime.UtcNow,
            Versions = [version]
        });
        await context.SaveChangesAsync();
        return version.Id;
    }
}

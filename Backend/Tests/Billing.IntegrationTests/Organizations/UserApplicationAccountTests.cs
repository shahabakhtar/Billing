using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Organizations;

[Collection(ApiCollection.Name)]
public class UserApplicationAccountTests
{
    private readonly BillingApiFactory _factory;

    public UserApplicationAccountTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task APerson_CanHaveOneAccountInEachProduct()
    {
        var userId = await SeedUserAsync();

        await AddAccountAsync(userId, Applications.SuitesId, Guid.NewGuid().ToString());
        await AddAccountAsync(userId, Applications.TimeLinksId, Random.Shared.Next(1, 1_000_000).ToString());

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await context.UserApplicationAccounts.CountAsync(account => account.UserId == userId && account.IsActive));
    }

    [Fact]
    public async Task ASecondAccountInTheSameProduct_IsRefused()
    {
        var userId = await SeedUserAsync();
        await AddAccountAsync(userId, Applications.SuitesId, Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddAccountAsync(userId, Applications.SuitesId, Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task OneProductAccount_CannotBelongToTwoPeople()
    {
        var externalId = Guid.NewGuid().ToString();
        await AddAccountAsync(await SeedUserAsync(), Applications.SuitesId, externalId);

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await AddAccountAsync(await SeedUserAsync(), Applications.SuitesId, externalId));
    }

    [Fact]
    public async Task AnEmptyProductId_IsRefused()
    {
        var userId = await SeedUserAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAccountAsync(userId, Applications.SuitesId, ""));
    }

    private async Task<Guid> SeedUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = Portal.ServiceClient,
            TenantId = Guid.NewGuid(),
            Email = $"person-{Guid.NewGuid():N}@example.com",
            FirstName = "Ali",
            AuthStatus = AuthStatus.Active
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user.Id;
    }

    private async Task AddAccountAsync(Guid userId, Guid applicationId, string externalId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.UserApplicationAccounts.Add(new UserApplicationAccount
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ApplicationId = applicationId,
            ExternalUserId = externalId,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }
}

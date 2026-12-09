using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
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
        var organizationId = await SeedOrganizationAsync();

        await AddAccountAsync(userId, organizationId, Applications.SuitesId, Guid.NewGuid().ToString());
        await AddAccountAsync(userId, organizationId, Applications.TimeLinksId, Guid.NewGuid().ToString());

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await context.UserApplicationAccounts.CountAsync(account => account.UserId == userId && account.IsActive));
    }

    [Fact]
    public async Task ASecondAccountInTheSameProductAndOrganization_IsRefused()
    {
        var userId = await SeedUserAsync();
        var organizationId = await SeedOrganizationAsync();
        await AddAccountAsync(userId, organizationId, Applications.SuitesId, Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddAccountAsync(userId, organizationId, Applications.SuitesId, Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task APerson_CanHaveAnAccountInTheSameProductInTwoOrganizations()
    {
        var userId = await SeedUserAsync();
        var externalId = Guid.NewGuid().ToString();
        var acme = await SeedOrganizationAsync();
        var beta = await SeedOrganizationAsync();

        await AddAccountAsync(userId, acme, Applications.SuitesId, externalId);
        await AddAccountAsync(userId, beta, Applications.SuitesId, externalId);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await context.UserApplicationAccounts.CountAsync(account => account.OrganizationId == acme && account.IsActive));
        Assert.Equal(1, await context.UserApplicationAccounts.CountAsync(account => account.OrganizationId == beta && account.IsActive));
    }

    [Fact]
    public async Task DeactivatingTheAccountInOneOrganization_LeavesTheOtherSeat()
    {
        var userId = await SeedUserAsync();
        var acme = await SeedOrganizationAsync();
        var beta = await SeedOrganizationAsync();
        await AddAccountAsync(userId, acme, Applications.SuitesId, "u-1");
        await AddAccountAsync(userId, beta, Applications.SuitesId, "u-1");

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = await context.UserApplicationAccounts.SingleAsync(entity => entity.OrganizationId == beta && entity.UserId == userId);
        account.IsActive = false;
        account.DeactivatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        Assert.Equal(1, await context.UserApplicationAccounts.CountAsync(entity =>
            entity.OrganizationId == acme && entity.ApplicationId == Applications.SuitesId && entity.IsActive));
        Assert.Equal(0, await context.UserApplicationAccounts.CountAsync(entity =>
            entity.OrganizationId == beta && entity.ApplicationId == Applications.SuitesId && entity.IsActive));
    }

    [Fact]
    public async Task OneProductId_CannotBelongToTwoPeopleInTheSameOrganization()
    {
        var organizationId = await SeedOrganizationAsync();
        var externalId = Guid.NewGuid().ToString();
        await AddAccountAsync(await SeedUserAsync(), organizationId, Applications.SuitesId, externalId);

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await AddAccountAsync(await SeedUserAsync(), organizationId, Applications.SuitesId, externalId));
    }

    [Fact]
    public async Task AnAccount_NeedsARealOrganization()
    {
        var userId = await SeedUserAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddAccountAsync(userId, Guid.NewGuid(), Applications.SuitesId, Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task AnEmptyProductId_IsRefused()
    {
        var userId = await SeedUserAsync();
        var organizationId = await SeedOrganizationAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAccountAsync(userId, organizationId, Applications.SuitesId, ""));
    }

    private async Task<Guid> SeedOrganizationAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = "Acme",
            Slug = $"acme-{Guid.NewGuid():N}",
            CreatedAt = DateTime.UtcNow
        };
        context.Organizations.Add(organization);
        await context.SaveChangesAsync();
        return organization.Id;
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

    private async Task AddAccountAsync(Guid userId, Guid organizationId, Guid applicationId, string externalId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.UserApplicationAccounts.Add(new UserApplicationAccount
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrganizationId = organizationId,
            ApplicationId = applicationId,
            ExternalUserId = externalId,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }
}

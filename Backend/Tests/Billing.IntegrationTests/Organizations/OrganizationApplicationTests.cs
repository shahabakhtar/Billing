using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Organizations;

[Collection(ApiCollection.Name)]
public class OrganizationApplicationTests
{
    private readonly BillingApiFactory _factory;

    public OrganizationApplicationTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AnOrganization_CanHaveOneAccountPerProduct_WithAnyIdFormat()
    {
        var organizationId = await SeedOrganizationAsync();

        await LinkAsync(organizationId, Applications.SuitesId, Guid.NewGuid().ToString());
        await LinkAsync(organizationId, Applications.TimeLinksId, Random.Shared.Next(1, 1_000_000).ToString());
        await LinkAsync(organizationId, Applications.MattermostId, $"k{Guid.NewGuid():N}"[..26]);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var links = await context.OrganizationApplications.Where(link => link.OrganizationId == organizationId).ToListAsync();
        Assert.Equal(3, links.Count);
        Assert.All(links, link => Assert.True(link.IsActive));
    }

    [Fact]
    public async Task ASecondAccountInTheSameProduct_IsRefused()
    {
        var organizationId = await SeedOrganizationAsync();
        await LinkAsync(organizationId, Applications.SuitesId, Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            LinkAsync(organizationId, Applications.SuitesId, Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task OneProductAccount_CannotBelongToTwoOrganizations()
    {
        var externalId = Guid.NewGuid().ToString();
        await LinkAsync(await SeedOrganizationAsync(), Applications.SuitesId, externalId);

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await LinkAsync(await SeedOrganizationAsync(), Applications.SuitesId, externalId));
    }

    [Fact]
    public async Task TheSameIdInDifferentProducts_IsAllowed()
    {
        var externalId = Guid.NewGuid().ToString();

        await LinkAsync(await SeedOrganizationAsync(), Applications.SuitesId, externalId);
        await LinkAsync(await SeedOrganizationAsync(), Applications.TimeLinksId, externalId);
    }

    [Fact]
    public async Task AnEmptyProductId_IsRefused()
    {
        var organizationId = await SeedOrganizationAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => LinkAsync(organizationId, Applications.SuitesId, ""));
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

    private async Task LinkAsync(Guid organizationId, Guid applicationId, string externalId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.OrganizationApplications.Add(new OrganizationApplication
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            ApplicationId = applicationId,
            ExternalOrganizationId = externalId,
            ProvisionedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }
}

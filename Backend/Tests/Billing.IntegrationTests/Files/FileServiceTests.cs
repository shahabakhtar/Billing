using Billing.Application.Exceptions;
using Billing.Application.Files;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Core.Domain.Entities.Files;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Invoices.InvoiceStructureTests;

namespace Billing.IntegrationTests.Files;

[Collection(ApiCollection.Name)]
public class FileServiceTests
{
    private static readonly byte[] Pdf = "%PDF-1.7 receipt"u8.ToArray();
    private readonly BillingApiFactory _factory;

    public FileServiceTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ASavedFile_IsReadBack_OnlyForItsOwnOrganization()
    {
        var organization = await SeedOrganizationAsync();
        var file = await SaveAsync(organization, "deposit slip.pdf", Pdf);

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<FileService>();
        var download = await service.OpenAsync(file.Id, organization);
        var copy = new MemoryStream();
        await using (download.Content)
            await download.Content.CopyToAsync(copy);

        Assert.Equal(Pdf, copy.ToArray());
        Assert.Equal("deposit slip.pdf", download.FileName);
        Assert.Equal("application/pdf", download.ContentType);
        await Assert.ThrowsAsync<NotFoundException>(() => service.OpenAsync(file.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task ADiscardedFile_CannotBeRead()
    {
        var organization = await SeedOrganizationAsync();
        var file = await SaveAsync(organization, "slip.pdf", Pdf);

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<FileService>();
        await service.DiscardAsync(file);

        await Assert.ThrowsAsync<NotFoundException>(() => service.OpenAsync(file.Id, organization));
    }

    [Fact]
    public async Task ARefusedUpload_AddsNoRow()
    {
        var organization = await SeedOrganizationAsync();

        await Assert.ThrowsAsync<ModelValidationException>(() => SaveAsync(organization, "slip.pdf", [1, 2, 3]));

        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .AppFiles.IgnoreQueryFilters().AnyAsync(file => file.OrganizationId == organization));
    }

    [Fact]
    public async Task APayment_CannotPointToAnotherOrganizationsFile()
    {
        var subscription = await SeedSubscriptionAsync(_factory);
        var invoice = NewInvoice(subscription, InvoiceKind.Renewal);
        var file = await SaveAsync(await SeedOrganizationAsync(), "slip.pdf", Pdf);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Add(invoice);
        await context.SaveChangesAsync();
        context.Add(new BillingInvoicePayment
        {
            Id = Guid.NewGuid(),
            TenantId = invoice.TenantId,
            BillingInvoiceId = invoice.Id,
            BillingGatewayId = await context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Cash).Select(gateway => gateway.Id).SingleAsync(),
            Amount = 5000m,
            Currency = Currency.PKR,
            Status = PaymentStatus.Succeeded,
            CreatedAt = DateTime.UtcNow,
            AttachmentFileId = file.Id
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    private async Task<Guid> SeedOrganizationAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var organization = new Organization { Id = Guid.NewGuid(), Name = "Files", Slug = $"files-{Guid.NewGuid():N}" };
        context.Organizations.Add(organization);
        await context.SaveChangesAsync();
        return organization.Id;
    }

    private async Task<AppFile> SaveAsync(Guid organizationId, string fileName, byte[] content)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<FileService>().SaveForEntityAsync(
            new FileUpload(fileName, new MemoryStream(content)), AttachmentFolders.Payments, organizationId, Guid.NewGuid());
    }
}

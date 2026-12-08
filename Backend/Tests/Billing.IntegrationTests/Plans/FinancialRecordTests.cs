using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class FinancialRecordTests
{
    private readonly BillingApiFactory _factory;

    public FinancialRecordTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DeletingAFinancialRecord_IsRefused_AndNothingIsSaved()
    {
        var eventId = await SeedWebhookEventAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var webhookEvent = await context.BillingWebhookEvents.SingleAsync(entity => entity.Id == eventId);
            context.BillingWebhookEvents.Remove(webhookEvent);

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
            Assert.Contains("never deleted", error.Message);
        }

        using var check = _factory.Services.CreateScope();
        Assert.True(await check.ServiceProvider.GetRequiredService<AppDbContext>()
            .BillingWebhookEvents.AnyAsync(entity => entity.Id == eventId));
    }

    [Fact]
    public async Task ChangingAFinancialRecord_StillSaves()
    {
        var eventId = await SeedWebhookEventAsync();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var webhookEvent = await context.BillingWebhookEvents.SingleAsync(entity => entity.Id == eventId);
        webhookEvent.ProcessedAt = DateTime.UtcNow;

        await context.SaveChangesAsync();
    }

    [Fact]
    public void NoFinancialRecord_IsDeletedByACascade()
    {
        using var scope = _factory.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<AppDbContext>().Model;

        var cascades = model.GetEntityTypes()
            .Where(type => typeof(IFinancialRecord).IsAssignableFrom(type.ClrType))
            .SelectMany(type => type.GetForeignKeys())
            .Where(foreignKey => foreignKey.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.ClientCascade)
            .Select(foreignKey => $"{foreignKey.DeclaringEntityType.ClrType.Name} -> {foreignKey.PrincipalEntityType.ClrType.Name}")
            .ToList();

        Assert.Empty(cascades);
    }

    private async Task<Guid> SeedWebhookEventAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var webhookEvent = new BillingWebhookEvent
        {
            Id = Guid.NewGuid(),
            GatewayCode = "test",
            ExternalEventId = Guid.NewGuid().ToString("N"),
            EventType = "payment.succeeded",
            ReceivedAt = DateTime.UtcNow
        };
        context.BillingWebhookEvents.Add(webhookEvent);
        await context.SaveChangesAsync();
        return webhookEvent.Id;
    }
}

using System.Text.Json;
using Billing.Application.Services;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Subscriptions;

[Collection(ApiCollection.Name)]
public class PolarWebhookTests
{
    private readonly BillingApiFactory _factory;

    public PolarWebhookTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task APaymentThatCannotBeApplied_IsRecordedAsFailed()
    {
        var eventId = $"evt_{Guid.NewGuid():N}";
        var body = JsonSerializer.Serialize(new { type = "order.paid", data = new { id = "order_1", metadata = new { invoice_id = Guid.NewGuid() } } });
        using var scope = _factory.Services.CreateScope();

        await scope.ServiceProvider.GetRequiredService<PolarWebhookService>().ProcessAsync(eventId, "order.paid", body);

        var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingWebhookEvents.AsNoTracking()
            .SingleAsync(item => item.ExternalEventId == eventId);
        Assert.Null(saved.ProcessedAt);
        Assert.NotNull(saved.Error);
    }
}

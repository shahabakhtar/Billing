using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IWebhookEventRepository : IGenericRepository<BillingWebhookEvent>
{
    Task<bool> IsAlreadyProcessedAsync(string gatewayCode, string externalEventId, CancellationToken ct = default);
}

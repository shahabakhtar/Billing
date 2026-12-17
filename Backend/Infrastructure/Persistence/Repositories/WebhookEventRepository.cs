using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class WebhookEventRepository : GenericRepository<BillingWebhookEvent>, IWebhookEventRepository
{
    public WebhookEventRepository(BaseInjector<BillingWebhookEvent> baseInjector) : base(baseInjector)
    {
    }

    public Task<bool> IsAlreadyProcessedAsync(string gatewayCode, string externalEventId, CancellationToken ct = default)
        => _context.BillingWebhookEvents
            .AnyAsync(e => e.GatewayCode == gatewayCode && e.ExternalEventId == externalEventId && e.ProcessedAt != null, ct);
}

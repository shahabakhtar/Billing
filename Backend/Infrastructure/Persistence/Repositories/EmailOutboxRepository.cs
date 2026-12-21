using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Emails;
using Billing.Infrastructure.Injectors;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class EmailOutboxRepository : GenericRepository<EmailOutboxMessage>, IEmailOutboxRepository
{
    public EmailOutboxRepository(BaseInjector<EmailOutboxMessage> baseInjector) : base(baseInjector)
    {
    }
}

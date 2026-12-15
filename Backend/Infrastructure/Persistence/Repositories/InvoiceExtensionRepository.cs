using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class InvoiceExtensionRepository : GenericRepository<InvoiceDueDateExtension>, IInvoiceExtensionRepository
{
    public InvoiceExtensionRepository(BaseInjector<InvoiceDueDateExtension> baseInjector) : base(baseInjector)
    {
    }
}

using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class PaymentRepository : GenericRepository<BillingInvoicePayment>, IPaymentRepository
{
    public PaymentRepository(BaseInjector<BillingInvoicePayment> baseInjector) : base(baseInjector)
    {
    }
}

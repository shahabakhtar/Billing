using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IInvoiceRepository : IGenericRepository<BillingInvoice>
{
    /// <summary>
    /// Takes the next number of the year's counter. Call it inside the transaction that saves the invoice: the
    /// counter row stays locked until that transaction ends, so numbers have no gaps and are never issued twice.
    /// </summary>
    Task<int> NextNumberAsync(int year, CancellationToken cancellationToken = default);

    /// <summary>Saves any pending changes on the shared DbContext, such as a queued email.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

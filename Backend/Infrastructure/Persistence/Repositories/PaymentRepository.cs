using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class PaymentRepository : GenericRepository<BillingInvoicePayment>, IPaymentRepository
{
    public PaymentRepository(BaseInjector<BillingInvoicePayment> baseInjector) : base(baseInjector)
    {
    }

    public async Task<PaymentSaveResult> SaveRecordedAsync(BillingInvoicePayment payment, CancellationToken cancellationToken = default)
    {
        _context.BillingInvoicePayments.Add(payment);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return PaymentSaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return PaymentSaveResult.InvoiceChanged;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } violation)
        {
            _context.ChangeTracker.Clear();
            return violation.ConstraintName == AppDbContext.SucceededPaymentIndex
                ? PaymentSaveResult.InvoiceChanged
                : PaymentSaveResult.ReferenceUsed;
        }
    }
}

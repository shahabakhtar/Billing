using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class InvoiceRepository : GenericRepository<BillingInvoice>, IInvoiceRepository
{
    public InvoiceRepository(BaseInjector<BillingInvoice> baseInjector) : base(baseInjector)
    {
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => _context.SaveChangesAsync(cancellationToken);

    public async Task<int> NextNumberAsync(int year, CancellationToken cancellationToken = default)
    {
        var numbers = await _context.Database
            .SqlQuery<int>($"""
                INSERT INTO "InvoiceNumberCounters" ("Year", "LastNumber") VALUES ({year}, 1)
                ON CONFLICT ("Year") DO UPDATE SET "LastNumber" = "InvoiceNumberCounters"."LastNumber" + 1
                RETURNING "LastNumber" AS "Value"
                """)
            .ToListAsync(cancellationToken);
        return numbers[0];
    }
}

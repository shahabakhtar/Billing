using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class OrganizationRepository : GenericRepository<Organization>, IOrganizationRepository
{
    public OrganizationRepository(BaseInjector<Organization> baseInjector) : base(baseInjector)
    {
    }

    public async Task<OrganizationSaveResult> SaveNewAsync(
        Organization organization, User? newOwner, TenantSubscription subscription, BillingInvoice invoice,
        CancellationToken cancellationToken = default)
    {
        _context.Organizations.Add(organization);
        if (newOwner != null)
            _context.Users.Add(newOwner);
        _context.TenantSubscriptions.Add(subscription);
        _context.BillingInvoices.Add(invoice);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return OrganizationSaveResult.Saved;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppDbContext.OrganizationSlugIndex or AppDbContext.UserEmailIndex
        } violation)
        {
            _context.ChangeTracker.Clear();
            return violation.ConstraintName == AppDbContext.UserEmailIndex
                ? OrganizationSaveResult.OwnerEmailUsed
                : OrganizationSaveResult.SlugUsed;
        }
    }
}

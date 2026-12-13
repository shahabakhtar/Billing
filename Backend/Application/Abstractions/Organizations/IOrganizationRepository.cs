using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public enum OrganizationSaveResult
{
    Saved,
    SlugUsed,
    OwnerEmailUsed
}

public interface IOrganizationRepository : IGenericRepository<Organization>
{
    /// <summary>
    /// Saves a new organization with its new owner (null when the owner already exists), first subscription and
    /// first invoice, plus anything already queued such as emails. On a clash nothing is saved and the pending
    /// changes are forgotten.
    /// </summary>
    Task<OrganizationSaveResult> SaveNewAsync(
        Organization organization, User? newOwner, TenantSubscription subscription, BillingInvoice invoice,
        CancellationToken cancellationToken = default);
}

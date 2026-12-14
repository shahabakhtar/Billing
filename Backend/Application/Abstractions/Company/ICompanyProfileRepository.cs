using Billing.Core.Domain.Entities;

namespace Billing.Application.Abstractions;

public interface ICompanyProfileRepository : IGenericRepository<CompanyProfile>
{
    /// <summary>Our company as the seller, with its address and country; null until it has been filled in.</summary>
    Task<CompanyProfile?> GetProfileAsync(CancellationToken cancellationToken = default);

    /// <summary>The profile, tracked for changes, with its address; null until it has been filled in.</summary>
    Task<CompanyProfile?> GetProfileToEditAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves the profile; false when someone else saved it since <paramref name="expectedVersion"/> was read.</summary>
    Task<bool> SaveProfileAsync(CompanyProfile profile, bool isNew, uint? expectedVersion, CancellationToken cancellationToken = default);
}

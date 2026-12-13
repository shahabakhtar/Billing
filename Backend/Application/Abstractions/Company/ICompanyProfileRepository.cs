using Billing.Core.Domain.Entities;

namespace Billing.Application.Abstractions;

public interface ICompanyProfileRepository : IGenericRepository<CompanyProfile>
{
    /// <summary>Our company as the seller, with its address and country; null until it has been filled in.</summary>
    Task<CompanyProfile?> GetProfileAsync(CancellationToken cancellationToken = default);
}

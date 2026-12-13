using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class CompanyProfileRepository : GenericRepository<CompanyProfile>, ICompanyProfileRepository
{
    public CompanyProfileRepository(BaseInjector<CompanyProfile> baseInjector) : base(baseInjector)
    {
    }

    public Task<CompanyProfile?> GetProfileAsync(CancellationToken cancellationToken = default)
        => _context.CompanyProfiles
            .AsNoTracking()
            .Include(profile => profile.Address)
                .ThenInclude(address => address!.Country)
            .OrderBy(profile => profile.Id)
            .FirstOrDefaultAsync(cancellationToken);
}

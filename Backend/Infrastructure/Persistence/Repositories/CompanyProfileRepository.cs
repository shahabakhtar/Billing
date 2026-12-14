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

    public Task<CompanyProfile?> GetProfileToEditAsync(CancellationToken cancellationToken = default)
        => _context.CompanyProfiles
            .Include(profile => profile.Address)
            .OrderBy(profile => profile.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> SaveProfileAsync(CompanyProfile profile, bool isNew, uint? expectedVersion, CancellationToken cancellationToken = default)
    {
        if (isNew)
        {
            // There is only ever one profile: a second admin filling it in at the same moment must reload.
            if (await _context.CompanyProfiles.AnyAsync(cancellationToken))
                return false;
            _context.CompanyProfiles.Add(profile);
        }
        else if (expectedVersion != null)
            _context.Entry(profile).Property(entity => entity.Version).OriginalValue = expectedVersion.Value;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}

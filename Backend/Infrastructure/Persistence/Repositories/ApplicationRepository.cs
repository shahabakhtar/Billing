using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class ApplicationRepository : GenericRepository<ProductApplication>, IApplicationRepository
{
    public ApplicationRepository(BaseInjector<ProductApplication> baseInjector) : base(baseInjector)
    {
    }

    public async Task<ApplicationDetailsDto?> GetDetailsAsync(Guid id, DateTime now, CancellationToken cancellationToken = default)
    {
        var details = await _context.Applications
            .AsNoTracking()
            .Where(application => application.Id == id)
            .Select(application => new ApplicationDetailsDto
            {
                Id = application.Id,
                Code = application.Code,
                Name = application.Name,
                Description = application.Description,
                IsActive = application.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (details == null)
            return null;

        details.Features = await _context.ApplicationFeatures
            .AsNoTracking()
            .Where(feature => feature.ApplicationId == id)
            .OrderBy(feature => feature.SortOrder)
            .ThenBy(feature => feature.Name)
            .Select(feature => new
            {
                Feature = feature,
                DisabledByName = _context.Users
                    .IgnoreQueryFilters()
                    .Where(user => user.Id == feature.DisabledBy)
                    .Select(user => user.FirstName + " " + user.LastName)
                    .FirstOrDefault()
            })
            .Select(row => new ApplicationFeatureDto
            {
                Id = row.Feature.Id,
                Code = row.Feature.Code,
                Name = row.Feature.Name,
                Description = row.Feature.Description,
                Kind = row.Feature.Kind,
                UnitLabel = row.Feature.UnitLabel,
                IsMandatory = row.Feature.IsMandatory,
                IsDisabled = row.Feature.IsDisabled && (row.Feature.DisabledUntil == null || row.Feature.DisabledUntil > now),
                DisabledReason = row.Feature.DisabledReason,
                DisabledMessage = row.Feature.DisabledMessage,
                DisabledUntil = row.Feature.DisabledUntil,
                DisabledAt = row.Feature.DisabledAt,
                DisabledByName = row.DisabledByName
            })
            .ToListAsync(cancellationToken);

        foreach (var feature in details.Features.Where(feature => !feature.IsDisabled))
        {
            feature.DisabledReason = null;
            feature.DisabledMessage = null;
            feature.DisabledUntil = null;
            feature.DisabledAt = null;
            feature.DisabledByName = null;
        }
        return details;
    }

    public Task<ApplicationFeature?> GetFeatureAsync(Guid applicationId, Guid featureId, CancellationToken cancellationToken = default)
        => _context.ApplicationFeatures
            .Include(feature => feature.Application)
            .FirstOrDefaultAsync(feature => feature.Id == featureId && feature.ApplicationId == applicationId, cancellationToken);

    public async Task SaveFeatureChangeAsync(ApplicationFeatureHistory entry, CancellationToken cancellationToken = default)
    {
        _context.ApplicationFeatureHistory.Add(entry);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<List<ApplicationFeatureHistoryDto>> GetFeatureHistoryAsync(Guid featureId, CancellationToken cancellationToken = default)
        => _context.ApplicationFeatureHistory
            .AsNoTracking()
            .Where(entry => entry.ApplicationFeatureId == featureId)
            .OrderByDescending(entry => entry.ChangedAt)
            .Select(entry => new ApplicationFeatureHistoryDto
            {
                Id = entry.Id,
                Change = entry.Change,
                Reason = entry.Reason,
                Message = entry.Message,
                Until = entry.Until,
                ChangedAt = entry.ChangedAt,
                ChangedByName = _context.Users
                    .IgnoreQueryFilters()
                    .Where(user => user.Id == entry.ChangedBy)
                    .Select(user => user.FirstName + " " + user.LastName)
                    .FirstOrDefault() ?? string.Empty
            })
            .ToListAsync(cancellationToken);
}

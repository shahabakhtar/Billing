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
                ParentFeatureId = row.Feature.ParentFeatureId,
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
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

    // Used by the background job (FeatureScheduleWorker). Only features disabled with an end time that has passed are enabled.
    public async Task<int> EnableExpiredFeaturesAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        var due = await _context.ApplicationFeatures
            .AsNoTracking()
            .Where(feature => feature.IsDisabled && feature.DisabledUntil != null && feature.DisabledUntil <= now)
            .Select(feature => new { feature.Id, Until = feature.DisabledUntil!.Value })
            .ToListAsync(cancellationToken);

        var enabled = 0;
        foreach (var feature in due)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // Matching the end time too means a feature disabled again since the query, or enabled by another run, is left alone.
            var changed = await _context.ApplicationFeatures
                .Where(entity => entity.Id == feature.Id && entity.IsDisabled && entity.DisabledUntil == feature.Until)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(entity => entity.IsDisabled, false)
                    .SetProperty(entity => entity.DisabledReason, (FeatureDisabledReason?)null)
                    .SetProperty(entity => entity.DisabledMessage, (string?)null)
                    .SetProperty(entity => entity.DisabledUntil, (DateTime?)null)
                    .SetProperty(entity => entity.DisabledAt, (DateTime?)null)
                    .SetProperty(entity => entity.DisabledBy, (Guid?)null), cancellationToken);
            if (changed == 0)
                continue;

            _context.ApplicationFeatureHistory.Add(new ApplicationFeatureHistory
            {
                Id = Guid.NewGuid(),
                ApplicationFeatureId = feature.Id,
                Change = ApplicationFeatureChange.EnabledAutomatically,
                ChangedAt = feature.Until
            });
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _context.ChangeTracker.Clear();
            enabled++;
        }
        return enabled;
    }
}

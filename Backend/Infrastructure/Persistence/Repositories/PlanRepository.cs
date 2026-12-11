using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class PlanRepository : GenericRepository<BillingPlan>, IPlanRepository
{
    public PlanRepository(BaseInjector<BillingPlan> baseInjector) : base(baseInjector)
    {
    }

    public async Task<PlanDetailsDto?> GetPlanDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var details = await _context.BillingPlans
            .AsNoTracking()
            .Where(plan => plan.Id == id)
            .Select(plan => new PlanDetailsDto
            {
                Id = plan.Id,
                Code = plan.Code,
                Name = plan.Name,
                Description = plan.Description,
                Interval = plan.Interval,
                IsActive = plan.IsActive,
                IsPublic = plan.IsPublic,
                Status = plan.Versions.Where(version => version.IsCurrent).Select(version => version.Status).FirstOrDefault(),
                VersionNumber = plan.Versions.Where(version => version.IsCurrent).Select(version => version.VersionNumber).FirstOrDefault(),
                TrialDays = plan.Versions.Where(version => version.IsCurrent).Select(version => version.TrialDays).FirstOrDefault(),
                SeatBillingModel = plan.Versions.Where(version => version.IsCurrent).Select(version => version.SeatBillingModel).FirstOrDefault(),
                ApplicationCount = plan.Versions.Where(version => version.IsCurrent).SelectMany(version => version.Applications).Count(),
                PriceCount = plan.Versions.Where(version => version.IsCurrent).SelectMany(version => version.Prices).Count(price => price.IsActive),
                CreatedAt = plan.CreatedAt,
                UpdatedAt = plan.UpdatedAt,
                Version = plan.Version
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (details == null)
            return null;

        var subscriptions = _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .Where(subscription => subscription.BillingPlanVersion.BillingPlanId == id);
        details.HasSubscriptions = await subscriptions.AnyAsync(cancellationToken);
        details.CurrentSubscriptionCount = await subscriptions.CountAsync(subscription => subscription.IsCurrent, cancellationToken);
        return details;
    }

    public Task<List<PlanCatalogApplicationDto>> GetApplicationsWithFeaturesAsync(CancellationToken cancellationToken = default)
        => _context.Applications
            .AsNoTracking()
            .Where(application => application.IsActive)
            .OrderBy(application => application.SortOrder).ThenBy(application => application.Name)
            .Select(application => new PlanCatalogApplicationDto
            {
                Id = application.Id,
                Code = application.Code,
                Name = application.Name,
                Features = application.Features
                    .OrderBy(feature => feature.SortOrder).ThenBy(feature => feature.Name)
                    .Select(feature => new PlanCatalogFeatureDto
                    {
                        Id = feature.Id,
                        Code = feature.Code,
                        Name = feature.Name,
                        Description = feature.Description,
                        Kind = feature.Kind,
                        UnitLabel = feature.UnitLabel,
                        IsMandatory = feature.IsMandatory,
                        IsUsers = feature.Code == ApplicationFeatures.UsersCode
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

    public Task<PlanApplicationsDto?> GetPlanApplicationsAsync(Guid planId, CancellationToken cancellationToken = default)
        => _context.BillingPlanVersions
            .AsNoTracking()
            .Where(version => version.BillingPlanId == planId && version.IsCurrent)
            .Select(version => new PlanApplicationsDto
            {
                PlanId = version.BillingPlanId,
                Status = version.Status,
                SeatBillingModel = version.SeatBillingModel,
                Version = version.Plan.Version,
                Applications = version.Applications
                    .OrderBy(planApplication => planApplication.SortOrder)
                    .Select(planApplication => new PlanApplicationDto
                    {
                        ApplicationId = planApplication.ApplicationId,
                        Name = planApplication.Application.Name,
                        Features = planApplication.Features
                            .OrderBy(feature => feature.ApplicationFeature.SortOrder)
                            .Select(feature => new PlanFeatureDto
                            {
                                ApplicationFeatureId = feature.ApplicationFeatureId,
                                Code = feature.ApplicationFeature.Code,
                                Name = feature.ApplicationFeature.Name,
                                Kind = feature.ApplicationFeature.Kind,
                                IsMandatory = feature.ApplicationFeature.IsMandatory,
                                IsEnabled = feature.IsEnabled,
                                IsUnlimited = feature.IsUnlimited,
                                Quantity = feature.Quantity,
                                MaxAdditionalQuantity = feature.MaxAdditionalQuantity,
                                AdditionalQuantityStep = feature.AdditionalQuantityStep
                            })
                            .ToList()
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

    public Task<List<PlanPriceRegionDto>> GetRegionsForPricesAsync(CancellationToken cancellationToken = default)
        => _context.BillingRegions
            .AsNoTracking()
            .Where(region => region.IsActive)
            .OrderByDescending(region => region.IsDefault)
            .ThenBy(region => region.Name)
            .Select(region => new PlanPriceRegionDto
            {
                Id = region.Id,
                Name = region.Name,
                Currency = region.Currency,
                IsDefault = region.IsDefault,
                Gateways = region.Gateways
                    .Where(link => link.IsEnabled && link.Gateway.IsActive)
                    .OrderBy(link => link.SortOrder)
                    .Select(link => new PlanPriceGatewayDto
                    {
                        Id = link.BillingGatewayId,
                        Code = link.Gateway.Code,
                        Name = link.Gateway.Name,
                        IsCash = link.Gateway.IsCash
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

    public async Task<PlanSaveResult> ReplacePriceAsync(
        BillingPlan plan, BillingPlanPrice replacement, uint? expectedVersion, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        if (expectedVersion != null)
            _context.Entry(plan).Property(entity => entity.Version).OriginalValue = expectedVersion.Value;
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            _context.BillingPlanPrices.Add(replacement);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PlanSaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            _context.ChangeTracker.Clear();
            return PlanSaveResult.ChangedByAnotherAdmin;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppDbContext.PlanActivePriceIndex
        })
        {
            await transaction.RollbackAsync(cancellationToken);
            _context.ChangeTracker.Clear();
            return PlanSaveResult.PriceAlreadyExists;
        }
    }

    public async Task<PlanPriceSwitchOffImpactDto?> GetPriceSwitchOffImpactAsync(Guid planId, Guid priceId, CancellationToken cancellationToken = default)
    {
        var price = await _context.BillingPlanPrices
            .AsNoTracking()
            .Where(entity => entity.Id == priceId && entity.Version.BillingPlanId == planId && entity.Version.IsCurrent)
            .Select(entity => new
            {
                entity.BillingPlanVersionId,
                entity.BillingRegionId,
                entity.IsActive,
                IsDefaultRegion = entity.Region.IsDefault,
                PlanIsActive = entity.Version.Plan.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (price == null)
            return null;

        var otherActiveInRegion = await _context.BillingPlanPrices.AnyAsync(other =>
            other.BillingPlanVersionId == price.BillingPlanVersionId && other.BillingRegionId == price.BillingRegionId
            && other.IsActive && other.Id != priceId, cancellationToken);
        var current = _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .Where(subscription => subscription.IsCurrent && subscription.BillingPlanVersion.BillingPlanId == planId);

        return new PlanPriceSwitchOffImpactDto
        {
            IsLastActivePriceInDefaultRegion = price.PlanIsActive && price.IsDefaultRegion && price.IsActive && !otherActiveInRegion,
            CurrentSubscriptionsInRegion = await current.CountAsync(subscription => subscription.BillingPlanPrice.BillingRegionId == price.BillingRegionId, cancellationToken),
            CurrentSubscriptionsOnThisPrice = await current.CountAsync(subscription => subscription.BillingPlanPriceId == priceId, cancellationToken)
        };
    }

    public Task<BillingPlan?> GetPlanToEditAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.BillingPlans
            .Include(plan => plan.Versions.Where(version => version.IsCurrent))
            .FirstOrDefaultAsync(plan => plan.Id == id, cancellationToken);

    public async Task<PlanSaveResult> SavePlanAsync(BillingPlan plan, bool isNew, uint? expectedVersion, CancellationToken cancellationToken = default)
    {
        if (isNew)
            _context.BillingPlans.Add(plan);
        else if (expectedVersion != null)
            _context.Entry(plan).Property(entity => entity.Version).OriginalValue = expectedVersion.Value;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return PlanSaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return PlanSaveResult.ChangedByAnotherAdmin;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppDbContext.PlanCodeIndex or AppDbContext.PlanNameIndex or AppDbContext.PlanActivePriceIndex
        } violation)
        {
            _context.ChangeTracker.Clear();
            return violation.ConstraintName switch
            {
                AppDbContext.PlanNameIndex => PlanSaveResult.NameUsed,
                AppDbContext.PlanActivePriceIndex => PlanSaveResult.PriceAlreadyExists,
                _ => PlanSaveResult.CodeUsed
            };
        }
    }

    public Task<bool> IsNameUsedAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default)
    {
        var lower = name.Trim().ToLower();
        return _context.BillingPlans.AnyAsync(plan => plan.Name.ToLower() == lower && plan.Id != exceptId, cancellationToken);
    }

    public Task<bool> IsCodeUsedAsync(string code, Guid? exceptId, CancellationToken cancellationToken = default)
    {
        var upper = code.Trim().ToUpper();
        return _context.BillingPlans.AnyAsync(plan => plan.Code.ToUpper() == upper && plan.Id != exceptId, cancellationToken);
    }

    public Task<List<string>> GetCodesStartingWithAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var upper = prefix.ToUpperInvariant();
        return _context.BillingPlans.AsNoTracking()
            .Where(plan => plan.Code.ToUpper().StartsWith(upper))
            .Select(plan => plan.Code)
            .ToListAsync(cancellationToken);
    }

    // Used by the background job (PlanPublishScheduleWorker).
    public Task<List<Guid>> GetPlanIdsDueToPublishAsync(DateTime now, CancellationToken cancellationToken = default)
        => _context.BillingPlanVersions
            .AsNoTracking()
            .Where(version => version.IsCurrent && version.Status == BillingPlanVersionStatus.Draft
                && version.PublishScheduledAt != null && version.PublishScheduledAt <= now)
            .OrderBy(version => version.PublishScheduledAt)
            .Select(version => version.BillingPlanId)
            .ToListAsync(cancellationToken);

    public Task<AdminContactDto?> GetAdminContactAsync(Guid userId, CancellationToken cancellationToken = default)
        => _context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new AdminContactDto(user.Email, user.FirstName, (user.FirstName + " " + user.LastName).Trim()))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HasSubscriptionsAsync(Guid planId, CancellationToken cancellationToken = default)
        => _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .AnyAsync(subscription => subscription.BillingPlanVersion.BillingPlanId == planId, cancellationToken);
}

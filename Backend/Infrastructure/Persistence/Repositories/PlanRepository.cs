using Billing.Application.Abstractions;
using Billing.Application.DTO;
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

    public async Task<PlanDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default)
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

    public Task<BillingPlan?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.BillingPlans
            .Include(plan => plan.Versions.Where(version => version.IsCurrent))
            .FirstOrDefaultAsync(plan => plan.Id == id, cancellationToken);

    public async Task<PlanSaveResult> TrySaveAsync(BillingPlan plan, bool isNew, uint? expectedVersion, CancellationToken cancellationToken = default)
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
            return PlanSaveResult.ChangedByOthers;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppDbContext.PlanCodeIndex or AppDbContext.PlanNameIndex
        } violation)
        {
            _context.ChangeTracker.Clear();
            return violation.ConstraintName == AppDbContext.PlanNameIndex ? PlanSaveResult.NameTaken : PlanSaveResult.CodeTaken;
        }
    }

    public Task<bool> NameTakenAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default)
    {
        var lower = name.Trim().ToLower();
        return _context.BillingPlans.AnyAsync(plan => plan.Name.ToLower() == lower && plan.Id != exceptId, cancellationToken);
    }

    public Task<bool> CodeTakenAsync(string code, Guid? exceptId, CancellationToken cancellationToken = default)
    {
        var upper = code.Trim().ToUpper();
        return _context.BillingPlans.AnyAsync(plan => plan.Code.ToUpper() == upper && plan.Id != exceptId, cancellationToken);
    }

    public Task<List<string>> CodesStartingWithAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var upper = prefix.ToUpperInvariant();
        return _context.BillingPlans.AsNoTracking()
            .Where(plan => plan.Code.ToUpper().StartsWith(upper))
            .Select(plan => plan.Code)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> HasSubscriptionsAsync(Guid planId, CancellationToken cancellationToken = default)
        => _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .AnyAsync(subscription => subscription.BillingPlanVersion.BillingPlanId == planId, cancellationToken);
}

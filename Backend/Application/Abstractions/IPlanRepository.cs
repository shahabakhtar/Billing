using Billing.Application.DTO;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IPlanRepository : IGenericRepository<BillingPlan>
{
    Task<PlanDetailsDto?> GetPlanDetailsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The plan with its current version, tracked for editing.</summary>
    Task<BillingPlan?> GetPlanToEditAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds the plan when it is new and saves. With <paramref name="expectedVersion"/>, refuses the save when another admin
    /// saved the plan since that version. Saves nothing when the code or name clashes with another plan's, and says which.
    /// </summary>
    Task<PlanSaveResult> SavePlanAsync(BillingPlan plan, bool isNew, uint? expectedVersion, CancellationToken cancellationToken = default);

    /// <summary>Whether another plan has this name, ignoring case and outer spaces.</summary>
    Task<bool> IsNameUsedAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Whether another plan has this code, ignoring case and outer spaces.</summary>
    Task<bool> IsCodeUsedAsync(string code, Guid? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Existing codes that start with the prefix, so a new code can take the next free suffix.</summary>
    Task<List<string>> GetCodesStartingWithAsync(string prefix, CancellationToken cancellationToken = default);

    /// <summary>Active applications with their features, in catalog order.</summary>
    Task<List<PlanCatalogApplicationDto>> GetApplicationsWithFeaturesAsync(CancellationToken cancellationToken = default);

    Task<PlanApplicationsDto?> GetPlanApplicationsAsync(Guid planId, CancellationToken cancellationToken = default);

    /// <summary>Active regions with the gateways attached and switched on there (and on in code), in checkout order.</summary>
    Task<List<PlanPriceRegionDto>> GetRegionsForPricesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the plan (with the old price already switched off), then adds <paramref name="replacement"/>, in one
    /// transaction, so the one-active-price rule never sees both rows active.
    /// </summary>
    Task<PlanSaveResult> ReplacePriceAsync(BillingPlan plan, BillingPlanPrice replacement, uint? expectedVersion, CancellationToken cancellationToken = default);

    /// <summary>Null when the price is not one of the plan's.</summary>
    Task<PlanPriceSwitchOffImpactDto?> GetPriceSwitchOffImpactAsync(Guid planId, Guid priceId, CancellationToken cancellationToken = default);

    /// <summary>Draft plans whose scheduled publish time is at or before <paramref name="now"/>.</summary>
    Task<List<Guid>> GetPlanIdsDueToPublishAsync(DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Null when the user no longer exists.</summary>
    Task<AdminContactDto?> GetAdminContactAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Whether any organization has ever subscribed to the plan, in any status.</summary>
    Task<bool> HasSubscriptionsAsync(Guid planId, CancellationToken cancellationToken = default);
}

public enum PlanSaveResult
{
    Saved,
    CodeUsed,
    NameUsed,
    ChangedByAnotherAdmin,
    PriceAlreadyExists
}

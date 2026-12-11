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

    /// <summary>The plan with its current version's applications, features and prices with their extras, tracked for editing.</summary>
    Task<BillingPlan?> GetPlanWithApplicationsAndPricesAsync(Guid planId, CancellationToken cancellationToken = default);

    /// <summary>Whether any organization has ever subscribed to the plan, in any status.</summary>
    Task<bool> HasSubscriptionsAsync(Guid planId, CancellationToken cancellationToken = default);
}

public enum PlanSaveResult
{
    Saved,
    CodeUsed,
    NameUsed,
    ChangedByAnotherAdmin
}

using Billing.Application.DTO;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IPlanRepository : IGenericRepository<BillingPlan>
{
    Task<PlanDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The plan with its current version, tracked for editing.</summary>
    Task<BillingPlan?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds the plan when it is new and saves. With <paramref name="expectedVersion"/>, refuses the save when another admin
    /// saved the plan since that version. Saves nothing when the code or name clashes with another plan's, and says which.
    /// </summary>
    Task<PlanSaveResult> TrySaveAsync(BillingPlan plan, bool isNew, uint? expectedVersion, CancellationToken cancellationToken = default);

    /// <summary>Whether another plan has this name, ignoring case and outer spaces.</summary>
    Task<bool> NameTakenAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Whether another plan has this code, ignoring case and outer spaces.</summary>
    Task<bool> CodeTakenAsync(string code, Guid? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Existing codes that start with the prefix, so a new code can take the next free suffix.</summary>
    Task<List<string>> CodesStartingWithAsync(string prefix, CancellationToken cancellationToken = default);

    /// <summary>Whether any organization has ever subscribed to the plan, in any status.</summary>
    Task<bool> HasSubscriptionsAsync(Guid planId, CancellationToken cancellationToken = default);
}

public enum PlanSaveResult
{
    Saved,
    CodeTaken,
    NameTaken,
    ChangedByOthers
}

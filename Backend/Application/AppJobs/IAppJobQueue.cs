namespace Billing.Application.AppJobs;

/// <summary>Queues work that runs after the request, and is tried again when it fails.</summary>
public interface IAppJobQueue
{
    /// <param name="startedByUserId">The admin who asked for it, saved as who linked the organization.</param>
    void QueueSuitesSetup(Guid organizationId, Guid? startedByUserId);
}

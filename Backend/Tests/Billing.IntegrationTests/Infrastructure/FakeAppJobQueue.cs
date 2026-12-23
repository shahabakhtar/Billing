using System.Collections.Concurrent;
using Billing.Application.AppJobs;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>Records what would be queued. Tests run the work themselves, so its result is known before they check it.</summary>
public sealed class FakeAppJobQueue : IAppJobQueue
{
    public ConcurrentQueue<(Guid OrganizationId, Guid? StartedByUserId)> SuitesSetups { get; } = new();

    public void QueueSuitesSetup(Guid organizationId, Guid? startedByUserId) => SuitesSetups.Enqueue((organizationId, startedByUserId));
}

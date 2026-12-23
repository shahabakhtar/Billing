using Billing.Application.AppJobs;
using Hangfire;

namespace Billing.WebApi.AppJobs;

/// <summary>
/// What Hangfire runs to set up a new organization in Company Suits. A failed run is tried again later: the setup is safe to
/// repeat, because Suits answers with the organization it already made for billing's id.
/// </summary>
[AutomaticRetry(Attempts = 5)]
public class SuitesSetupJob
{
    private readonly SuitesSetupService _setup;

    public SuitesSetupJob(SuitesSetupService setup)
    {
        _setup = setup;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public Task Run(Guid organizationId, Guid? startedByUserId, CancellationToken cancellationToken)
        => _setup.SetUpAsync(organizationId, startedByUserId, cancellationToken);
}

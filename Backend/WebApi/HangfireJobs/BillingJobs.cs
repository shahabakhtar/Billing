using Billing.Application.Services;
using Hangfire;

namespace Billing.WebApi.HangfireJobs;

/// <summary>
/// What Hangfire runs. Hangfire fills in the cancellation tokens. A failed run is not retried: the next one looks for the same
/// work again, and a quick retry could repeat a card charge.
/// </summary>
[AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
public class BillingJobs
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<BillingJobs> _logger;

    public BillingJobs(IServiceScopeFactory scopes, ILogger<BillingJobs> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    // One job, because unpaid invoices must be dealt with before anything is renewed.
    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task MoveUnpaidInvoicesAndRenew(CancellationToken cancellationToken)
    {
        var moved = await Run<SubscriptionLifecycleService>(service => service.MoveUnpaidInvoices(cancellationToken));
        if (moved > 0)
            _logger.LogInformation("Moved {Count} subscription(s) with unpaid invoices on.", moved);

        var renewed = await Run<RenewalService>(service => service.RenewDueSubscriptions(cancellationToken));
        if (renewed > 0)
            _logger.LogInformation("Renewed or ended {Count} subscription(s) at the end of their cycle.", renewed);
    }

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task PublishScheduledPlans(CancellationToken cancellationToken)
    {
        var published = await Run<PlanPublishService>(service => service.PublishScheduledPlans(cancellationToken));
        if (published > 0)
            _logger.LogInformation("Published {Count} scheduled plan(s).", published);
    }

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task EnableExpiredFeatures(CancellationToken cancellationToken)
    {
        var enabled = await Run<ApplicationService>(service => service.EnableExpiredFeatures(cancellationToken));
        if (enabled > 0)
            _logger.LogInformation("Enabled {Count} feature(s) whose end time passed.", enabled);
    }

    #region Private helpers

    // A scope for each service: entities tracked by one must not leak into the next.
    private async Task<int> Run<TService>(Func<TService, Task<int>> run) where TService : notnull
    {
        using var scope = _scopes.CreateScope();
        return await run(scope.ServiceProvider.GetRequiredService<TService>());
    }

    #endregion
}

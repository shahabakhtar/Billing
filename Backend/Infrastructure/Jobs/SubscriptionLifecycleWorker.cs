using Billing.Application.Config;
using Billing.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Jobs;

/// <summary>Moves unpaid invoices and their subscriptions on, every PollIntervalSeconds while the API is running.</summary>
public sealed class SubscriptionLifecycleWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly SubscriptionLifecycleConfig _options;
    private readonly ILogger<SubscriptionLifecycleWorker> _logger;

    public SubscriptionLifecycleWorker(IServiceScopeFactory scopes, IOptions<SubscriptionLifecycleConfig> options, ILogger<SubscriptionLifecycleWorker> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Subscription lifecycle worker is disabled (SubscriptionLifecycle:Enabled = false).");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var changed = await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycleService>().MoveUnpaidInvoices(stoppingToken);
                // A separate scope: the first run's tracked entities must not leak into the renewals.
                using var renewalScope = _scopes.CreateScope();
                var renewed = await renewalScope.ServiceProvider.GetRequiredService<RenewalService>().RenewDueSubscriptions(stoppingToken);
                if (renewed > 0)
                    _logger.LogInformation("Renewed or ended {Count} subscription(s) at the end of their cycle.", renewed);
                if (changed > 0)
                    _logger.LogInformation("Moved {Count} subscription(s) with unpaid invoices on.", changed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // A database outage must not stop the worker for good; the next run tries again.
                _logger.LogError(exception, "Subscription lifecycle run failed.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}

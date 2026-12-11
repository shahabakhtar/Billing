using Billing.Application.Config;
using Billing.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Jobs;

/// <summary>Publishes plans whose scheduled publish time has passed, every PollIntervalSeconds while the API is running.</summary>
public sealed class PlanPublishScheduleWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly PlanPublishScheduleConfig _options;
    private readonly ILogger<PlanPublishScheduleWorker> _logger;

    public PlanPublishScheduleWorker(IServiceScopeFactory scopes, IOptions<PlanPublishScheduleConfig> options, ILogger<PlanPublishScheduleWorker> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Plan publish schedule worker is disabled (PlanPublishSchedule:Enabled = false).");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var published = await scope.ServiceProvider.GetRequiredService<PlanPublishService>().PublishScheduledPlans(stoppingToken);
                if (published > 0)
                    _logger.LogInformation("Published {Count} scheduled plan(s).", published);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // A database outage must not stop the worker for good; the next run tries again.
                _logger.LogError(exception, "Plan publish schedule run failed.");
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

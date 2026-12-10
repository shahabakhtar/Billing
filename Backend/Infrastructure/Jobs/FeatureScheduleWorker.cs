using Billing.Application.Config;
using Billing.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Jobs;

/// <summary>Enables features whose end time has passed, every PollIntervalSeconds while the API is running.</summary>
public sealed class FeatureScheduleWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly FeatureScheduleConfig _options;
    private readonly ILogger<FeatureScheduleWorker> _logger;

    public FeatureScheduleWorker(IServiceScopeFactory scopes, IOptions<FeatureScheduleConfig> options, ILogger<FeatureScheduleWorker> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Feature schedule worker is disabled (FeatureSchedule:Enabled = false).");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var enabled = await scope.ServiceProvider.GetRequiredService<ApplicationService>().EnableExpiredFeatures(stoppingToken);
                if (enabled > 0)
                    _logger.LogInformation("Enabled {Count} feature(s) whose end time passed.", enabled);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // A database outage must not stop the worker for good; the next run tries again.
                _logger.LogError(exception, "Feature schedule run failed.");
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

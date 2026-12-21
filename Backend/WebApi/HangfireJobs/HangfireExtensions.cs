using Billing.Application.Config;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Billing.WebApi.HangfireJobs;

public static class HangfireExtensions
{
    public static IServiceCollection AddHangfireJobs(this IServiceCollection services)
    {
        services.AddHangfire((provider, hangfire) =>
        {
            // Another application name gives Hangfire a pool of its own, so its workers can't take the connections requests need.
            var connectionString = new NpgsqlConnectionStringBuilder(provider.GetRequiredService<IOptions<ConnectionStringsConfig>>().Value.DefaultConnection)
            {
                ApplicationName = "Billing Hangfire"
            }.ConnectionString;
            hangfire
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(
                    storage => storage.UseNpgsqlConnection(connectionString),
                    // Without it a run longer than 30 minutes would be started a second time while it is still going.
                    new PostgreSqlStorageOptions { UseSlidingInvisibilityTimeout = true });
        });
        services.AddHangfireServer(server => server.WorkerCount = 3);
        return services;
    }

    /// <summary>Schedules every job. One turned off in the settings ("SubscriptionLifecycle:Enabled" = false) is removed.</summary>
    public static void UseHangfireJobs(this WebApplication app)
    {
        var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
        var settings = app.Configuration;

        const string lifecycle = "subscription-lifecycle";
        if (settings.GetValue("SubscriptionLifecycle:Enabled", true))
        {
            jobs.AddOrUpdate<BillingJobs>(lifecycle, job => job.MoveUnpaidInvoicesAndRenew(CancellationToken.None), Cron.Hourly());
            // Also at startup, so a restart does not wait for the next hour.
            jobs.Trigger(lifecycle);
        }
        else
            jobs.RemoveIfExists(lifecycle);

        const string publish = "publish-scheduled-plans";
        if (settings.GetValue("PlanPublishSchedule:Enabled", true))
            jobs.AddOrUpdate<BillingJobs>(publish, job => job.PublishScheduledPlans(CancellationToken.None), Cron.Minutely());
        else
            jobs.RemoveIfExists(publish);

        const string features = "enable-expired-features";
        if (settings.GetValue("FeatureSchedule:Enabled", true))
            jobs.AddOrUpdate<BillingJobs>(features, job => job.EnableExpiredFeatures(CancellationToken.None), Cron.Minutely());
        else
            jobs.RemoveIfExists(features);
    }
}

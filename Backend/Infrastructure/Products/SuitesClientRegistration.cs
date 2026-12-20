using Billing.Application.Abstractions;
using Billing.Application.Config;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Billing.Infrastructure.Products;

public static class SuitesClientRegistration
{
    public const int MaxRetries = 2;

    public static IHttpClientBuilder AddSuitesClient(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SuitesConfig>()
            .Bind(configuration.GetSection("Products:Suites"))
            .Validate(suites => suites.IsValid, "Products:Suites needs BaseUrl (the absolute http(s) address of Company Suits) and SigningSecret.")
            .ValidateOnStart();

        // The longest wait for an answer, with every retry included.
        var client = services.AddHttpClient<ISuitesClient, SuitesClient>(http => http.Timeout = TimeSpan.FromSeconds(15));

        client.AddResilienceHandler("suites", pipeline =>
        {
            // Retries when Suites can't be reached, is too slow, or answers 5xx, 408 or 429. Safe because this client
            // only reads; a call that changes something must not be retried this way.
            pipeline.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = MaxRetries,
                Delay = TimeSpan.FromMilliseconds(500),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true
            });
            // Added after the retry, so it limits each attempt and not all of them together.
            pipeline.AddTimeout(TimeSpan.FromSeconds(4));
        });
        return client;
    }
}

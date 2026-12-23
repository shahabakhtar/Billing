using Billing.Application.Abstractions;
using Billing.Application.AppJobs;
using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.DependencyInjection;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in memory against a throwaway PostgreSQL container and a Mailpit container that catches
/// every email. Startup runs the same migrations and seeders as production.
/// </summary>
public sealed class BillingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const int MailpitSmtpPort = 1025;
    private const int MailpitHttpPort = 8025;

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("billing_tests")
        .Build();

    private readonly IContainer _mailpit = new ContainerBuilder()
        .WithImage("axllent/mailpit:latest")
        .WithPortBinding(MailpitSmtpPort, true)
        .WithPortBinding(MailpitHttpPort, true)
        .WithWaitStrategy(Wait.ForUnixContainer()
            .UntilHttpRequestIsSucceeded(request => request.ForPort(MailpitHttpPort).ForPath("/api/v1/info")))
        .Build();

    private readonly string _uploadPath = Path.Combine(Path.GetTempPath(), $"billing-tests-{Guid.NewGuid():N}");

    /// <summary>Reads what the API sent. Available after the fixture has started.</summary>
    public MailpitClient Mailpit { get; private set; } = null!;

    public FakePolarClient Polar { get; } = new();
    public FakeSuitesClient Suites { get; } = new();
    public FakeAppJobQueue Jobs { get; } = new();

    public string MailpitHost => _mailpit.Hostname;
    public int MailpitSmtpMappedPort => _mailpit.GetMappedPublicPort(MailpitSmtpPort);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // Added last, so these values win over every appsettings file (including appsettings.Development.json).
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = _database.GetConnectionString(),
            ["Jwt:Key"] = TestSettings.JwtKey,
            ["Jwt:Issuer"] = TestSettings.JwtIssuer,
            ["Jwt:Audience"] = TestSettings.JwtAudience,
            ["SeedAdmin:Email"] = TestSettings.AdminEmail,
            ["SeedAdmin:Password"] = TestSettings.AdminPassword,
            ["EmailConfiguration:SMTPServer"] = MailpitHost,
            ["EmailConfiguration:SMTPPort"] = MailpitSmtpMappedPort.ToString(),
            ["EmailConfiguration:Email"] = "",
            ["EmailConfiguration:Password"] = "",
            ["EmailConfiguration:EnableSSL"] = "false",
            ["EmailConfiguration:FromEmail"] = TestSettings.SenderEmail,
            // Tests send emails themselves (EmailOutboxProcessor) so results are deterministic.
            ["EmailOutbox:Enabled"] = "false",
            ["FeatureSchedule:Enabled"] = "false",
            ["PlanPublishSchedule:Enabled"] = "false",
            ["SubscriptionLifecycle:Enabled"] = "false",
            // Every test calls from the same address; RateLimitingTests sets its own low limits.
            ["RateLimiting:SignInPerMinute"] = "100000",
            ["RateLimiting:PublicPaymentPerMinute"] = "100000",
            ["AdminPortal:Url"] = TestSettings.AdminPortalUrl,
            ["Products:Suites:BaseUrl"] = "http://suites.test",
            ["Products:Suites:SigningSecret"] = TestSettings.SuitesSigningSecret,
            ["FileStorage:Type"] = "LocalStorage",
            ["FileStorage:LocalStorage:UploadPath"] = _uploadPath
        }));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IPolarClient>(Polar);
            services.AddSingleton<ISuitesClient>(Suites);
            services.AddSingleton<IAppJobQueue>(Jobs);
        });
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_database.StartAsync(), _mailpit.StartAsync());
        Mailpit = new MailpitClient(new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(MailpitHttpPort)}"));
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        Mailpit?.Dispose();
        await _mailpit.DisposeAsync();
        await _database.DisposeAsync();
        if (Directory.Exists(_uploadPath))
            Directory.Delete(_uploadPath, recursive: true);
    }
}

/// <summary>
/// All API tests share one set of containers and one app instance; xUnit runs the tests in this collection one at a time.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<BillingApiFactory>
{
    public const string Name = "Api";
}

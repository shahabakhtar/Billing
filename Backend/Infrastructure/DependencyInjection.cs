using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Config;
using Billing.Application.Emails;
using Billing.Application.Files;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Files;
using Billing.Infrastructure.Injectors;
using Billing.Infrastructure.Interceptors;
using Billing.Infrastructure.Jobs;
using Billing.Infrastructure.Invoices;
using Billing.Infrastructure.Payments;
using Billing.Infrastructure.Products;
using Billing.Infrastructure.Persistence;
using Billing.Infrastructure.Persistence.Repositories;
using Billing.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Request identity. Current user and tenant are resolved from the HTTP context for each request.
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<ICurrentTenant>(provider => provider.GetRequiredService<IHttpContextAccessor>().GetCurrentTenant());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IRegionRepository, RegionRepository>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IGatewayRepository, GatewayRepository>();
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IInvoiceExtensionRepository, InvoiceExtensionRepository>();
        services.AddScoped<IWebhookEventRepository, WebhookEventRepository>();
        services.AddScoped<ICompanyProfileRepository, CompanyProfileRepository>();
        services.AddScoped<IInvoicePdfRenderer, InvoicePdfRenderer>();
        services.AddScoped<IAppFileRepository, AppFileRepository>();
        services.AddOptions<FileStorageConfig>()
            .Bind(configuration.GetSection("FileStorage"))
            .Validate(storage => storage.IsValid, "FileStorage:S3:BucketName and Region are required when FileStorage:Type is S3.")
            .ValidateOnStart();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        services.AddSingleton<IFileStorageService, S3FileStorageService>();
        services.AddScoped<FileStorageFactory>();
        services.AddScoped<IAccessTokenFactory, AccessTokenFactory>();
        services.AddScoped(typeof(BaseInjector<>));
        services.AddScoped<ControllerInjector>();

        // Fail startup when the database connection string is missing.
        services.AddOptions<ConnectionStringsConfig>()
            .Bind(configuration.GetSection("ConnectionStrings"))
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.DefaultConnection), "ConnectionStrings:DefaultConnection is required.")
            .ValidateOnStart();

        // PostgreSQL. Split queries avoid cartesian explosion, and the interceptor turns deletes into soft deletes.
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IOptions<ConnectionStringsConfig>>().Value.DefaultConnection;
            options.UseNpgsql(connectionString, npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
                .AddInterceptors(new SoftDeleteInterceptor());
        });

        AddEmail(services, configuration);

        services.AddOptions<FeatureScheduleConfig>().Bind(configuration.GetSection("FeatureSchedule"));
        services.AddHostedService<FeatureScheduleWorker>();
        services.AddOptions<PlanPublishScheduleConfig>().Bind(configuration.GetSection("PlanPublishSchedule"));
        services.AddHostedService<PlanPublishScheduleWorker>();
        services.AddOptions<SubscriptionLifecycleConfig>().Bind(configuration.GetSection("SubscriptionLifecycle"));
        services.AddHostedService<SubscriptionLifecycleWorker>();

        services.AddOptions<PolarConfig>()
            .Bind(configuration.GetSection("Payment:Polar"));
        services.AddScoped<IPolarClient, PolarClient>();

        services.AddOptions<SuitesConfig>().Bind(configuration.GetSection("Products:Suites"));
        services.AddHttpClient<ISuitesClient, SuitesClient>(client => client.Timeout = TimeSpan.FromSeconds(10));

        return services;
    }

    /// <summary>
    /// Email outbox: services queue emails in their own transaction, and EmailOutboxWorker sends them over SMTP.
    /// </summary>
    private static void AddEmail(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EmailConfiguration>()
            .Bind(configuration.GetSection("EmailConfiguration"))
            .Validate(email => email.Validate().Count == 0,
                "EmailConfiguration is invalid: SMTPServer, SMTPPort and a sender address are required, and Password is required when Email is set.")
            .ValidateOnStart();
        services.AddOptions<EmailOutboxConfig>().Bind(configuration.GetSection("EmailOutbox"));

        // Templated emails: services queue a model, EmailService renders its Razor template into the outbox.
        services.AddSingleton<EmailTemplateRenderer>();
        services.AddScoped<IEmailService, EmailService>();
        //Add Emails to the database
        services.AddScoped<IEmailOutbox, EmailOutbox>();
        //Service used to send emails
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<EmailOutboxProcessor>();
        services.AddHostedService<EmailOutboxWorker>();
    }
}

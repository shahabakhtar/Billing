using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Config;
using Billing.Infrastructure.Injectors;
using Billing.Infrastructure.Interceptors;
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

        return services;
    }
}

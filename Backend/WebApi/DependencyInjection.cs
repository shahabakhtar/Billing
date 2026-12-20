using Billing.Application.Config;
using Billing.WebApi.ServiceBuilders;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;

namespace Billing.WebApi;

public static class DependencyInjection
{
    public static IServiceCollection AddWebApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Enter the JWT token."
                };
                document.SecurityRequirements.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    }] = []
                });
                return Task.CompletedTask;
            });
        });

        services.AddJwtService(configuration);
        // Validated by SystemUserSeeder only when it has to create the first admin.
        services.AddOptions<SeedAdminConfig>().Bind(configuration.GetSection("SeedAdmin"));
        services.AddOptions<AdminPortalConfig>()
            .Bind(configuration.GetSection("AdminPortal"))
            .Validate(
                portal => Uri.TryCreate(portal.Url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp),
                "AdminPortal:Url must be the admin portal's absolute http(s) address; invitation emails link to it.")
            .ValidateOnStart();
        services.AddAuthorization();
        services.AddApiControllers();
        services.AddHealthChecks();
        services.AddRateLimiting(configuration);

        services.AddOptions<CorsConfig>()
            .Configure(options => options.Origins = configuration.GetSection("CorsOrigins").Get<string[]>() ?? [])
            .ValidateOnStart();

        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IOptions<CorsConfig>>((cors, settings) =>
            {
                var origins = settings.Value.Origins;
                cors.AddPolicy("dev", policy => policy.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader().AllowCredentials());
                cors.AddPolicy("production", policy => policy.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader().AllowCredentials());
            });

        return services;
    }
}

using Billing.Application.Config;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;

namespace Billing.WebApi.ServiceBuilders;

public static class JwtServiceBuilder
{
    public static IServiceCollection AddJwtService(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtConfig>()
            .Bind(configuration.GetSection("Jwt"))
            .Validate(jwt => jwt.Validate().Count == 0,
                $"Jwt configuration is invalid: Key (at least {JwtConfig.MinimumKeyBytes} characters), Issuer and Audience are required.")
            .ValidateOnStart();

        services.AddOptions<SecurityKeyConfig>()
            .Bind(configuration.GetSection("SecurityKeySetting"))
            .Validate(setting => !string.IsNullOrWhiteSpace(setting.SecurityKeyName), "SecurityKeySetting:SecurityKeyName is required.")
            .ValidateOnStart();

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        }).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtConfig>, IOptions<SecurityKeyConfig>>((options, jwtOptions, securityKeyOptions) =>
            {
                var jwt = jwtOptions.Value;
                var securityKey = securityKeyOptions.Value;
                var key = Encoding.ASCII.GetBytes(jwt.Key);

                options.IncludeErrorDetails = true;
                options.RequireHttpsMetadata = false;
                options.SaveToken = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = ClaimTypes.NameIdentifier,
                    RoleClaimType = ClaimTypes.Role,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var authorization = context.Request.Headers.Authorization.FirstOrDefault();
                        if (!string.IsNullOrEmpty(authorization) && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                        {
                            context.Token = authorization["Bearer ".Length..].Trim();
                            return Task.CompletedTask;
                        }

                        var custom = context.Request.Headers[securityKey.SecurityKeyName].FirstOrDefault();
                        if (!string.IsNullOrEmpty(custom))
                            context.Token = custom;

                        return Task.CompletedTask;
                    }
                };
            });

        return services;
    }
}

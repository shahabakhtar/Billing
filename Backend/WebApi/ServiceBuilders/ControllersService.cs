using Billing.WebApi.Filters;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;

namespace Billing.WebApi.ServiceBuilders;

public static class ControllersService
{
    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.SuppressModelStateInvalidFilter = true;
        });

        services.AddControllers(options =>
        {
            options.Filters.Add<FluentValidationFilter>();
            options.Filters.Add<ApiResponseResultFilter>();
        }).AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
            options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        return services;
    }
}

using Billing.Application;
using Billing.Infrastructure;
using Billing.Infrastructure.Persistence;
using Billing.WebApi;
using Billing.WebApi.AppJobs;
using Billing.WebApi.HangfireJobs;
using Billing.WebApi.Middlewares;
using Billing.WebApi.Extensions;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog((context, configuration) => configuration
        .MinimumLevel.Information()
        .WriteTo.Console()
        .Enrich.FromLogContext()
        .ReadFrom.Configuration(context.Configuration));

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddWebApi(builder.Configuration);
    builder.Services.AddHangfireJobs();
    builder.Services.AddAppJobs();

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await database.Database.MigrateAsync();
    }

    app.Seed();
    app.UseHangfireJobs();

    app.UseForwardedHeaders();
    app.UseMiddleware<GlobalExceptionHandlerMiddleware>();
    app.UseCors(app.Environment.IsProduction() ? "production" : "dev");
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseMiddleware<AuthAndPermissionMiddleware>();
    app.MapHealthChecks("/health");
    app.MapControllers();
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.Run();
}
// EF tooling (dotnet ef) stops the host on purpose after reading the model; that is not a crash.
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Application terminated unexpectedly during startup");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

// Lets the integration tests host the API in memory with WebApplicationFactory<Program>.
public partial class Program;

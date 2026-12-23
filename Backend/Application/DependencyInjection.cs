using Billing.Application.AppJobs;
using Billing.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(ApplicationAssembly.Assembly);
        services.AddAutoMapper(ApplicationAssembly.Assembly);
        services.AddScoped<AuthService>();
        services.AddScoped<AdminUserService>();
        services.AddScoped<InvitationService>();
        services.AddScoped<PasswordService>();
        services.AddScoped<RoleService>();
        services.AddScoped<RegionService>();
        services.AddScoped<PlanService>();
        services.AddScoped<PlanPriceService>();
        services.AddScoped<PlanPublishService>();
        services.AddScoped<SubscriptionLifecycleService>();
        services.AddScoped<RenewalService>();
        services.AddScoped<SuitesSubscriptionService>();
        services.AddScoped<GatewayService>();
        services.AddScoped<ApplicationService>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<OrganizationReadService>();
        services.AddScoped<CompanyProfileService>();
        services.AddScoped<FileService>();
        services.AddScoped<InvoiceReadService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<InvoiceActionService>();
        services.AddScoped<InvoiceEmailService>();
        services.AddScoped<ChoosePlanService>();
        services.AddScoped<ExtrasPurchaseService>();
        services.AddScoped<SuitesLinkService>();
        services.AddScoped<SuitesSetupService>();
        services.AddScoped<PolarPaymentService>();
        services.AddScoped<PolarWebhookService>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}

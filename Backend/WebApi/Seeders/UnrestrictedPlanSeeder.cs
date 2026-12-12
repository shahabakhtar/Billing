using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.WebApi.Seeders;

/// <summary>
/// Creates the Unrestricted plan and keeps it complete: every application and feature, switched on, quota features
/// unlimited, and a 0 Cash price in every region. It only adds; nothing is ever removed from the plan.
/// Runs after the applications and gateways seeders. Regions created later get their price when they are saved.
/// </summary>
public static class UnrestrictedPlanSeeder
{
    public static void SeedUnrestrictedPlan(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        Seed(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public static void Seed(AppDbContext context)
    {
        var now = DateTime.UtcNow;
        var plan = context.BillingPlans
            .Include(entity => entity.Versions.Where(version => version.IsCurrent))
                .ThenInclude(version => version.Applications)
                    .ThenInclude(application => application.Features)
            .Include(entity => entity.Versions.Where(version => version.IsCurrent))
                .ThenInclude(version => version.Prices)
            .SingleOrDefault(entity => entity.IsUnrestricted)
            ?? CreatePlan(context, now);

        plan.Code = UnrestrictedPlan.Code;
        plan.Name = UnrestrictedPlan.Name;
        plan.Description = UnrestrictedPlan.Description;
        plan.Interval = UnrestrictedPlan.Interval;
        plan.IsPublic = false;
        plan.IsActive = true;

        var version = plan.Versions.Single();
        version.Status = BillingPlanVersionStatus.Published;
        version.PublishedAt ??= now;
        version.PublishScheduledAt = null;
        version.PublishScheduledBy = null;
        version.TrialDays = 0;

        AddApplicationsAndFeatures(context, version);
        AddCashPrices(context, version, now);

        if (context.ChangeTracker.HasChanges())
        {
            plan.UpdatedAt = now;
            context.SaveChanges();
        }
    }

    private static BillingPlan CreatePlan(AppDbContext context, DateTime now)
    {
        var lowerName = UnrestrictedPlan.Name.ToLower();
        if (context.BillingPlans.Any(other => other.Code == UnrestrictedPlan.Code || other.Name.ToLower() == lowerName))
            throw new InvalidOperationException(
                $"Another plan already uses the name {UnrestrictedPlan.Name} or the code {UnrestrictedPlan.Code}. Rename it so the Unrestricted plan can be created.");

        var plan = new BillingPlan
        {
            Id = Guid.NewGuid(),
            IsUnrestricted = true,
            CreatedAt = now,
            Versions =
            [
                new BillingPlanVersion
                {
                    Id = Guid.NewGuid(),
                    VersionNumber = 1,
                    IsCurrent = true,
                    SeatBillingModel = SeatBillingModel.SeatBundle,
                    CreatedAt = now
                }
            ]
        };
        context.BillingPlans.Add(plan);
        return plan;
    }

    private static void AddApplicationsAndFeatures(AppDbContext context, BillingPlanVersion version)
    {
        var applications = context.Applications.AsNoTracking().OrderBy(application => application.SortOrder).ToList();
        var features = context.ApplicationFeatures.AsNoTracking().ToList();

        foreach (var application in applications)
        {
            var planApplication = version.Applications.FirstOrDefault(existing => existing.ApplicationId == application.Id);
            if (planApplication == null)
            {
                planApplication = new BillingPlanApplication
                {
                    ApplicationId = application.Id,
                    SortOrder = version.Applications.Count == 0 ? 0 : version.Applications.Max(existing => existing.SortOrder) + 1
                };
                version.Applications.Add(planApplication);
            }

            foreach (var feature in features.Where(feature => feature.ApplicationId == application.Id))
            {
                var planFeature = planApplication.Features.FirstOrDefault(existing => existing.ApplicationFeatureId == feature.Id);
                if (planFeature == null)
                {
                    planFeature = new BillingPlanFeature { ApplicationId = application.Id, ApplicationFeatureId = feature.Id };
                    planApplication.Features.Add(planFeature);
                }

                var unlimited = feature.Kind == FeatureKind.Quota;
                if (!planFeature.IsEnabled || planFeature.IsUnlimited != unlimited || planFeature.Quantity != null
                    || planFeature.MaxAdditionalQuantity != 0 || planFeature.AdditionalQuantityStep != 1)
                {
                    planFeature.IsEnabled = true;
                    planFeature.IsUnlimited = unlimited;
                    planFeature.Quantity = null;
                    planFeature.MaxAdditionalQuantity = 0;
                    planFeature.AdditionalQuantityStep = 1;
                }
            }
        }
    }

    private static void AddCashPrices(AppDbContext context, BillingPlanVersion version, DateTime now)
    {
        var cashId = context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Cash).Select(gateway => gateway.Id).Single();
        var regions = context.BillingRegions.AsNoTracking().Select(region => new { region.Id, region.Currency }).ToList();

        foreach (var region in regions)
        {
            var price = version.Prices.FirstOrDefault(existing =>
                existing.IsActive && existing.BillingRegionId == region.Id && existing.BillingGatewayId == cashId);
            if (price == null)
            {
                version.Prices.Add(new BillingPlanPrice
                {
                    BillingRegionId = region.Id,
                    BillingGatewayId = cashId,
                    Currency = region.Currency,
                    Amount = 0,
                    CreatedAt = now
                });
            }
            else if (price.Currency != region.Currency || price.Amount != 0)
            {
                price.Currency = region.Currency;
                price.Amount = 0;
            }
        }
    }
}

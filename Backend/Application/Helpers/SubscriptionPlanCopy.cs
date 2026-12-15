using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Helpers;

/// <summary>Copies a plan version into a subscription, shared by first subscriptions and renewals. Nothing here reads or writes the database.</summary>
public static class SubscriptionPlanCopy
{
    public static string ExtraLabel(ApplicationFeature feature)
        => string.IsNullOrWhiteSpace(feature.UnitLabel) ? feature.Name.ToLowerInvariant() : feature.UnitLabel;

    // One row per feature of every application in the plan; features the plan leaves out are copied switched off.
    public static List<SubscriptionPlanFeature> CopyApplications(
        TenantSubscription subscription, BillingPlanVersion version, IReadOnlyCollection<ProductApplication> applications)
    {
        var features = new List<SubscriptionPlanFeature>();
        foreach (var planApplication in version.Applications.OrderBy(item => item.SortOrder))
        {
            var application = applications.First(item => item.Id == planApplication.ApplicationId);
            var copy = new SubscriptionPlanApplication
            {
                Id = Guid.NewGuid(),
                TenantId = subscription.TenantId,
                TenantSubscriptionId = subscription.Id,
                ApplicationId = application.Id,
                Application = application,
                SortOrder = planApplication.SortOrder
            };
            foreach (var catalogFeature in application.Features.OrderBy(feature => feature.SortOrder))
            {
                var planFeature = planApplication.Features.FirstOrDefault(feature => feature.ApplicationFeatureId == catalogFeature.Id);
                var included = planFeature is { IsEnabled: true };
                copy.Features.Add(new SubscriptionPlanFeature
                {
                    Id = Guid.NewGuid(),
                    TenantId = subscription.TenantId,
                    TenantSubscriptionId = subscription.Id,
                    SubscriptionPlanApplicationId = copy.Id,
                    PlanApplication = copy,
                    ApplicationId = application.Id,
                    ApplicationFeatureId = catalogFeature.Id,
                    ApplicationFeature = catalogFeature,
                    IsEnabled = included,
                    IsUnlimited = included && planFeature!.IsUnlimited,
                    Quantity = included ? planFeature!.Quantity : null,
                    MaxAdditionalQuantity = included ? planFeature!.MaxAdditionalQuantity : 0,
                    AdditionalQuantityStep = included ? Math.Max(1, planFeature!.AdditionalQuantityStep) : 1,
                    SeatBillingModel = catalogFeature.Code == ApplicationFeatures.UsersCode ? version.SeatBillingModel : null
                });
            }
            features.AddRange(copy.Features);
            subscription.PlanApplications.Add(copy);
        }
        return features;
    }

    public static void CopyPrice(
        TenantSubscription subscription, BillingPlanPrice price, BillingInterval interval, BillingPlanVersion version, List<SubscriptionPlanFeature> features)
    {
        var copy = new SubscriptionPlanPrice
        {
            Id = Guid.NewGuid(),
            TenantId = subscription.TenantId,
            TenantSubscriptionId = subscription.Id,
            BillingRegionId = price.BillingRegionId,
            BillingGatewayId = price.BillingGatewayId,
            Currency = price.Currency,
            Amount = price.Amount,
            Interval = interval
        };
        var planFeatures = version.Applications.SelectMany(application => application.Features).ToDictionary(feature => feature.Id);
        foreach (var extra in price.FeatureExtras)
        {
            if (!planFeatures.TryGetValue(extra.BillingPlanFeatureId, out var planFeature))
                continue;
            var feature = features.FirstOrDefault(item => item.ApplicationFeatureId == planFeature.ApplicationFeatureId);
            // An extra row exists only for a feature that sells extras.
            if (feature == null || !feature.IsEnabled || feature.IsUnlimited || feature.MaxAdditionalQuantity <= 0)
                continue;
            copy.FeatureExtras.Add(new SubscriptionPlanPriceFeatureExtra
            {
                Id = Guid.NewGuid(),
                TenantId = subscription.TenantId,
                TenantSubscriptionId = subscription.Id,
                SubscriptionPlanPriceId = copy.Id,
                SubscriptionPlanFeatureId = feature.Id,
                Feature = feature,
                ExtraUnitAmount = extra.ExtraUnitAmount
            });
        }
        subscription.PlanPrice = copy;
    }
}

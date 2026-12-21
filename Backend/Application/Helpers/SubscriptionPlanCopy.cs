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

    /// <summary>"Suites, extra users, 2 packs of 10" for an invoice line; packs of 1 are not mentioned, the quantity says it.</summary>
    public static string ExtraLineDescription(string applicationName, ApplicationFeature feature, int units, int step)
    {
        var description = $"{applicationName}, extra {ExtraLabel(feature)}";
        if (step <= 1)
            return description;
        var packs = BillingPricing.Packs(units, step);
        return $"{description}, {packs} {(packs == 1 ? "pack" : "packs")} of {step}";
    }

    // One row per feature of every application in the plan; features the plan leaves out are copied switched off.
    public static List<SubscriptionPlanFeature> CopyApplications(
        TenantSubscription subscription, BillingPlanVersion version, IReadOnlyCollection<ProductApplication> applications)
    {
        var features = new List<SubscriptionPlanFeature>();
        foreach (var planApplication in version.Applications.OrderBy(item => item.SortOrder))
        {
            var application = applications.First(item => item.Id == planApplication.ApplicationId);
            var copy = NewApplication(subscription, application.Id, planApplication.SortOrder);
            copy.Application = application;
            foreach (var catalogFeature in application.Features.OrderBy(feature => feature.SortOrder))
            {
                var planFeature = planApplication.Features.FirstOrDefault(feature => feature.ApplicationFeatureId == catalogFeature.Id);
                var feature = NewFeature(subscription, copy, catalogFeature);
                feature.ApplicationFeature = catalogFeature;
                SetLimits(feature, catalogFeature, planFeature, version);
                copy.Features.Add(feature);
            }
            features.AddRange(copy.Features);
            subscription.PlanApplications.Add(copy);
        }
        return features;
    }

    /// <param name="Features">Every feature row of the copy after the refresh.</param>
    /// <param name="Added">New rows the caller must save as inserts.</param>
    /// <param name="Removed">Rows the caller must delete.</param>
    public sealed record Refreshed(List<SubscriptionPlanFeature> Features, List<object> Added, List<object> Removed);

    /// <summary>
    /// Brings an existing copy up to date with the plan's current version and price, row by row. The subscription must be
    /// loaded with its plan copy. Catalog rows are only read, never attached to the copy.
    /// </summary>
    public static Refreshed Refresh(
        TenantSubscription subscription, BillingPlanVersion version, BillingPlanPrice price, BillingInterval interval,
        IReadOnlyCollection<ProductApplication> applications)
    {
        var features = new List<SubscriptionPlanFeature>();
        var added = new List<object>();
        var removed = new List<object>();

        foreach (var planApplication in version.Applications.OrderBy(item => item.SortOrder))
        {
            var application = applications.First(item => item.Id == planApplication.ApplicationId);
            var copy = subscription.PlanApplications.FirstOrDefault(item => item.ApplicationId == application.Id);
            var isNewCopy = copy == null;
            if (copy == null)
            {
                copy = NewApplication(subscription, application.Id, planApplication.SortOrder);
                subscription.PlanApplications.Add(copy);
                added.Add(copy);
            }
            else
            {
                copy.SortOrder = planApplication.SortOrder;
            }

            foreach (var catalogFeature in application.Features.OrderBy(feature => feature.SortOrder))
            {
                var planFeature = planApplication.Features.FirstOrDefault(feature => feature.ApplicationFeatureId == catalogFeature.Id);
                var feature = copy.Features.FirstOrDefault(item => item.ApplicationFeatureId == catalogFeature.Id);
                if (feature == null)
                {
                    feature = NewFeature(subscription, copy, catalogFeature);
                    copy.Features.Add(feature);
                    if (!isNewCopy)
                        added.Add(feature);
                }
                SetLimits(feature, catalogFeature, planFeature, version);
                features.Add(feature);
            }
        }

        var inPlan = version.Applications.Select(item => item.ApplicationId).ToHashSet();
        foreach (var feature in subscription.PlanApplications.Where(item => !inPlan.Contains(item.ApplicationId)).SelectMany(item => item.Features))
            SetLimits(feature, null, null, version);

        RefreshPrice(subscription, price, interval, version, features, added, removed);
        return new Refreshed(features, added, removed);
    }

    private static SubscriptionPlanApplication NewApplication(TenantSubscription subscription, Guid applicationId, int sortOrder) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        TenantSubscriptionId = subscription.Id,
        ApplicationId = applicationId,
        SortOrder = sortOrder
    };

    private static SubscriptionPlanFeature NewFeature(TenantSubscription subscription, SubscriptionPlanApplication copy, ApplicationFeature catalogFeature) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        TenantSubscriptionId = subscription.Id,
        SubscriptionPlanApplicationId = copy.Id,
        PlanApplication = copy,
        ApplicationId = copy.ApplicationId,
        ApplicationFeatureId = catalogFeature.Id
    };

    // A null planFeature, or one that is switched off, leaves the feature switched off in the copy.
    private static void SetLimits(SubscriptionPlanFeature feature, ApplicationFeature? catalogFeature, BillingPlanFeature? planFeature, BillingPlanVersion version)
    {
        var included = planFeature is { IsEnabled: true };
        feature.IsEnabled = included;
        feature.IsUnlimited = included && planFeature!.IsUnlimited;
        feature.Quantity = included ? planFeature!.Quantity : null;
        feature.MaxAdditionalQuantity = included ? planFeature!.MaxAdditionalQuantity : 0;
        feature.AdditionalQuantityStep = included ? Math.Max(1, planFeature!.AdditionalQuantityStep) : 1;
        feature.SeatBillingModel = catalogFeature?.Code == ApplicationFeatures.UsersCode ? version.SeatBillingModel : null;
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
        foreach (var (feature, amount) in ExtrasSold(price, version, features))
        {
            copy.FeatureExtras.Add(new SubscriptionPlanPriceFeatureExtra
            {
                Id = Guid.NewGuid(),
                TenantId = subscription.TenantId,
                TenantSubscriptionId = subscription.Id,
                SubscriptionPlanPriceId = copy.Id,
                SubscriptionPlanFeatureId = feature.Id,
                Feature = feature,
                ExtraPackAmount = amount
            });
        }
        subscription.PlanPrice = copy;
    }

    private static void RefreshPrice(
        TenantSubscription subscription, BillingPlanPrice price, BillingInterval interval, BillingPlanVersion version,
        List<SubscriptionPlanFeature> features, List<object> added, List<object> removed)
    {
        var copy = subscription.PlanPrice!;
        copy.BillingRegionId = price.BillingRegionId;
        copy.BillingGatewayId = price.BillingGatewayId;
        copy.Currency = price.Currency;
        copy.Amount = price.Amount;
        copy.Interval = interval;

        var wanted = ExtrasSold(price, version, features).ToDictionary(item => item.Feature.Id);
        foreach (var existing in copy.FeatureExtras.ToList())
        {
            if (wanted.Remove(existing.SubscriptionPlanFeatureId, out var item))
            {
                existing.ExtraPackAmount = item.Amount;
                continue;
            }
            copy.FeatureExtras.Remove(existing);
            removed.Add(existing);
        }
        foreach (var (feature, amount) in wanted.Values)
        {
            var extra = new SubscriptionPlanPriceFeatureExtra
            {
                Id = Guid.NewGuid(),
                TenantId = subscription.TenantId,
                TenantSubscriptionId = subscription.Id,
                SubscriptionPlanPriceId = copy.Id,
                SubscriptionPlanFeatureId = feature.Id,
                ExtraPackAmount = amount
            };
            copy.FeatureExtras.Add(extra);
            added.Add(extra);
        }
    }

    // An extra row exists only for a feature that is in the plan, limited and sells extras.
    private static IEnumerable<(SubscriptionPlanFeature Feature, decimal Amount)> ExtrasSold(
        BillingPlanPrice price, BillingPlanVersion version, List<SubscriptionPlanFeature> features)
    {
        var planFeatures = version.Applications.SelectMany(application => application.Features).ToDictionary(feature => feature.Id);
        foreach (var extra in price.FeatureExtras)
        {
            if (!planFeatures.TryGetValue(extra.BillingPlanFeatureId, out var planFeature))
                continue;
            var feature = features.FirstOrDefault(item => item.ApplicationFeatureId == planFeature.ApplicationFeatureId);
            if (feature == null || !feature.IsEnabled || feature.IsUnlimited || feature.MaxAdditionalQuantity <= 0)
                continue;
            yield return (feature, extra.ExtraPackAmount);
        }
    }
}

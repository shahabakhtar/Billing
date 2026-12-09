using System.Globalization;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>What an organization gets from a plan; built from a subscription copy, a published version or a draft.</summary>
public sealed record PlanTerms(decimal Amount, Currency Currency, BillingInterval Interval, IReadOnlyList<PlanApplicationTerms> Applications)
{
    /// <summary>The caller loads PlanPrice (with FeatureExtras) and PlanApplications (with Features).</summary>
    public static PlanTerms FromSubscription(TenantSubscription subscription)
    {
        var price = subscription.PlanPrice
            ?? throw new InvalidOperationException("The subscription's price copy is not loaded.");
        var extras = price.FeatureExtras.ToDictionary(extra => extra.SubscriptionPlanFeatureId, extra => extra.ExtraUnitAmount);

        return new PlanTerms(
            price.Amount,
            price.Currency,
            price.Interval,
            subscription.PlanApplications
                .OrderBy(planApplication => planApplication.SortOrder)
                .Select(planApplication => new PlanApplicationTerms(
                    planApplication.ApplicationId,
                    planApplication.Features
                        .Select(feature => new PlanFeatureTerms(
                            feature.ApplicationFeatureId, feature.IsEnabled, feature.IsUnlimited, feature.Quantity,
                            feature.MaxAdditionalQuantity, feature.AdditionalQuantityStep,
                            extras.TryGetValue(feature.Id, out var amount) ? amount : null))
                        .ToList()))
                .ToList());
    }

    /// <summary>The price is the one for the organization's region; its extras are passed in because the price has no navigation to them.</summary>
    public static PlanTerms FromPlan(
        BillingPlan plan, BillingPlanVersion version, BillingPlanPrice price, IEnumerable<BillingPlanPriceFeatureExtra> extras)
    {
        var extraAmounts = extras
            .Where(extra => extra.BillingPlanPriceId == price.Id)
            .ToDictionary(extra => extra.BillingPlanFeatureId, extra => extra.ExtraUnitAmount);

        return new PlanTerms(
            price.Amount,
            price.Currency,
            plan.Interval,
            version.Applications
                .OrderBy(planApplication => planApplication.SortOrder)
                .Select(planApplication => new PlanApplicationTerms(
                    planApplication.ApplicationId,
                    planApplication.Features
                        .Select(feature => new PlanFeatureTerms(
                            feature.ApplicationFeatureId, feature.IsEnabled, feature.IsUnlimited, feature.Quantity,
                            feature.MaxAdditionalQuantity, feature.AdditionalQuantityStep,
                            extraAmounts.TryGetValue(feature.Id, out var amount) ? amount : null))
                        .ToList()))
                .ToList());
    }
}

public sealed record PlanApplicationTerms(Guid ApplicationId, IReadOnlyList<PlanFeatureTerms> Features);

public sealed record PlanFeatureTerms(
    Guid ApplicationFeatureId,
    bool IsEnabled,
    bool IsUnlimited,
    int? Quantity,
    int MaxAdditionalQuantity,
    int AdditionalQuantityStep,
    decimal? ExtraUnitAmount);

public enum PlanDifferenceType
{
    Price = 0,
    Currency = 1,
    Interval = 2,
    ApplicationAdded = 3,
    ApplicationRemoved = 4,
    FeatureEnabled = 5,
    FeatureDisabled = 6,
    Quantity = 7,
    BecameUnlimited = 8,
    BecameLimited = 9,
    MaxAdditionalQuantity = 10,
    AdditionalQuantityStep = 11,
    ExtraUnitAmount = 12
}

/// <summary>Whether a difference is good or bad for the customer.</summary>
public enum PlanDifferenceEffect
{
    Better = 0,
    Worse = 1,
    Neutral = 2
}

public sealed record PlanDifference(
    PlanDifferenceType Type,
    PlanDifferenceEffect Effect,
    Guid? ApplicationId,
    Guid? ApplicationFeatureId,
    string? OldValue,
    string? NewValue);

/// <summary>
/// Differences between what an organization has and what it would get. Seat model, names and sort order are not compared;
/// whether current usage still fits needs usage counts and is checked elsewhere.
/// </summary>
public static class PlanComparison
{
    private const string Unlimited = "unlimited";

    public static IReadOnlyList<PlanDifference> Compare(PlanTerms current, PlanTerms next)
    {
        var differences = new List<PlanDifference>();
        var sameCurrency = current.Currency == next.Currency;

        if (!sameCurrency)
            differences.Add(Header(PlanDifferenceType.Currency, PlanDifferenceEffect.Neutral, current.Currency.ToString(), next.Currency.ToString()));
        if (!sameCurrency || current.Amount != next.Amount)
            differences.Add(Header(
                PlanDifferenceType.Price,
                sameCurrency ? MoreIsWorse(current.Amount, next.Amount) : PlanDifferenceEffect.Neutral,
                Format(current.Amount),
                Format(next.Amount)));
        if (current.Interval != next.Interval)
            differences.Add(Header(PlanDifferenceType.Interval, PlanDifferenceEffect.Neutral, current.Interval.ToString(), next.Interval.ToString()));

        var currentApplications = current.Applications.ToDictionary(application => application.ApplicationId);
        var nextIds = next.Applications.Select(application => application.ApplicationId).ToHashSet();

        foreach (var application in next.Applications)
        {
            if (!currentApplications.TryGetValue(application.ApplicationId, out var before))
            {
                differences.Add(new PlanDifference(
                    PlanDifferenceType.ApplicationAdded, PlanDifferenceEffect.Better, application.ApplicationId, null, null, null));
                continue;
            }

            CompareFeatures(application.ApplicationId, before.Features, application.Features, sameCurrency, differences);
        }

        foreach (var application in current.Applications.Where(application => !nextIds.Contains(application.ApplicationId)))
            differences.Add(new PlanDifference(
                PlanDifferenceType.ApplicationRemoved, PlanDifferenceEffect.Worse, application.ApplicationId, null, null, null));

        return differences;
    }

    private static void CompareFeatures(
        Guid applicationId,
        IReadOnlyList<PlanFeatureTerms> current,
        IReadOnlyList<PlanFeatureTerms> next,
        bool sameCurrency,
        List<PlanDifference> differences)
    {
        var currentFeatures = current.ToDictionary(feature => feature.ApplicationFeatureId);
        var nextIds = next.Select(feature => feature.ApplicationFeatureId).ToHashSet();

        foreach (var after in next)
        {
            var before = currentFeatures.GetValueOrDefault(after.ApplicationFeatureId);
            var wasEnabled = before?.IsEnabled == true;

            if (!wasEnabled && after.IsEnabled)
                differences.Add(Feature(PlanDifferenceType.FeatureEnabled, PlanDifferenceEffect.Better, applicationId, after, null, null));
            else if (wasEnabled && !after.IsEnabled)
                differences.Add(Feature(PlanDifferenceType.FeatureDisabled, PlanDifferenceEffect.Worse, applicationId, after, null, null));
            else if (wasEnabled && after.IsEnabled)
                CompareLimits(applicationId, before!, after, sameCurrency, differences);
        }

        foreach (var before in current.Where(feature => feature.IsEnabled && !nextIds.Contains(feature.ApplicationFeatureId)))
            differences.Add(Feature(PlanDifferenceType.FeatureDisabled, PlanDifferenceEffect.Worse, applicationId, before, null, null));
    }

    private static void CompareLimits(
        Guid applicationId, PlanFeatureTerms before, PlanFeatureTerms after, bool sameCurrency, List<PlanDifference> differences)
    {
        if (!before.IsUnlimited && after.IsUnlimited)
            differences.Add(Feature(PlanDifferenceType.BecameUnlimited, PlanDifferenceEffect.Better, applicationId, after,
                FormatCount(before.Quantity), Unlimited));
        else if (before.IsUnlimited && !after.IsUnlimited)
            differences.Add(Feature(PlanDifferenceType.BecameLimited, PlanDifferenceEffect.Worse, applicationId, after,
                Unlimited, FormatCount(after.Quantity)));
        else if (before.Quantity != after.Quantity && before.Quantity is int oldQuantity && after.Quantity is int newQuantity)
            differences.Add(Feature(PlanDifferenceType.Quantity, MoreIsBetter(oldQuantity, newQuantity), applicationId, after,
                FormatCount(oldQuantity), FormatCount(newQuantity)));

        if (before.MaxAdditionalQuantity != after.MaxAdditionalQuantity)
            differences.Add(Feature(PlanDifferenceType.MaxAdditionalQuantity,
                MoreIsBetter(before.MaxAdditionalQuantity, after.MaxAdditionalQuantity), applicationId, after,
                FormatCount(before.MaxAdditionalQuantity), FormatCount(after.MaxAdditionalQuantity)));

        if (before.AdditionalQuantityStep != after.AdditionalQuantityStep)
            differences.Add(Feature(PlanDifferenceType.AdditionalQuantityStep, PlanDifferenceEffect.Neutral, applicationId, after,
                FormatCount(before.AdditionalQuantityStep), FormatCount(after.AdditionalQuantityStep)));

        if (before.ExtraUnitAmount is decimal oldExtra && after.ExtraUnitAmount is decimal newExtra && (oldExtra != newExtra || !sameCurrency))
            differences.Add(Feature(PlanDifferenceType.ExtraUnitAmount,
                sameCurrency ? MoreIsWorse(oldExtra, newExtra) : PlanDifferenceEffect.Neutral, applicationId, after,
                Format(oldExtra), Format(newExtra)));
    }

    private static PlanDifference Header(PlanDifferenceType type, PlanDifferenceEffect effect, string oldValue, string newValue) =>
        new(type, effect, null, null, oldValue, newValue);

    private static PlanDifference Feature(
        PlanDifferenceType type, PlanDifferenceEffect effect, Guid applicationId, PlanFeatureTerms feature, string? oldValue, string? newValue) =>
        new(type, effect, applicationId, feature.ApplicationFeatureId, oldValue, newValue);

    private static PlanDifferenceEffect MoreIsBetter(decimal before, decimal after) =>
        after > before ? PlanDifferenceEffect.Better : PlanDifferenceEffect.Worse;

    private static PlanDifferenceEffect MoreIsWorse(decimal before, decimal after) =>
        after > before ? PlanDifferenceEffect.Worse : PlanDifferenceEffect.Better;

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string? FormatCount(int? value) => value?.ToString(CultureInfo.InvariantCulture);
}

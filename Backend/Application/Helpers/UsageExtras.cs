using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Helpers;

/// <summary>The extras an application's current usage needs on a plan.</summary>
public static class UsageExtras
{
    /// <param name="usage">Units in use, by feature code.</param>
    /// <returns>Extras by application feature, or null when the usage is above what the plan allows with every extra bought.</returns>
    public static Dictionary<Guid, int>? Needed(
        BillingPlanVersion version, ProductApplication application, IReadOnlyDictionary<string, int> usage)
    {
        var needed = new Dictionary<Guid, int>();
        foreach (var planFeature in version.Applications.Where(item => item.ApplicationId == application.Id).SelectMany(item => item.Features))
        {
            var code = application.Features.FirstOrDefault(feature => feature.Id == planFeature.ApplicationFeatureId)?.Code;
            if (!planFeature.IsEnabled || code == null || !usage.TryGetValue(code, out var used))
                continue;

            var extra = BillingPricing.ExtraUnitsFor(
                new FeatureLimit(planFeature.Quantity, planFeature.IsUnlimited, planFeature.MaxAdditionalQuantity, planFeature.AdditionalQuantityStep), used);
            if (!extra.Fits)
                return null;
            if (extra.Units > 0)
                needed[planFeature.ApplicationFeatureId] = extra.Units;
        }
        return needed;
    }
}

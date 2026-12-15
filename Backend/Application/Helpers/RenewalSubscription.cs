using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Helpers;

/// <summary>
/// Builds the subscription that continues a paid one, with its own copy of the plan as it is now, and its renewal
/// invoice. Nothing here reads or writes the database.
/// </summary>
public static class RenewalSubscription
{
    /// <param name="Fits">False when usage needs more extras than the plan sells; nothing is renewed then.</param>
    public sealed record Result(TenantSubscription Subscription, BillingInvoice Invoice, RenewalTerms Terms, bool Fits);

    /// <param name="usageExtras">Extras each feature's usage needs, by application feature. Empty until usage is counted.</param>
    public static Result Build(
        TenantSubscription previous,
        string countryCode,
        BillingPlan plan,
        BillingPlanVersion version,
        BillingPlanPrice price,
        IReadOnlyCollection<ProductApplication> applications,
        IReadOnlyDictionary<Guid, int> usageExtras,
        InvoiceParties parties,
        DateTime now)
    {
        var organizationId = previous.TenantId;
        var terms = RenewalTerms.For(previous.CurrentPeriodEnd, DateOnly.FromDateTime(now), plan.Interval);
        var subscriptionId = Guid.NewGuid();
        var subscription = new TenantSubscription
        {
            Id = subscriptionId,
            TenantId = organizationId,
            BillingPlanVersionId = version.Id,
            BillingPlanPriceId = price.Id,
            CountryCode = countryCode,
            IsCurrent = true,
            StartedAt = now,
            CreatedAt = now,
            ReplacedSubscriptionId = previous.Id,
            CurrentPeriodStart = terms.PeriodStart,
            CurrentPeriodEnd = terms.PeriodEnd
        };
        var features = SubscriptionPlanCopy.CopyApplications(subscription, version, applications);
        SubscriptionPlanCopy.CopyPrice(subscription, price, plan.Interval, version, features);

        var invoiceId = Guid.NewGuid();
        var lines = new List<BillingInvoiceLine>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = organizationId,
                BillingInvoiceId = invoiceId,
                LineType = InvoiceLineType.Plan,
                Description = $"{plan.Name} plan, {(plan.Interval == BillingInterval.Yearly ? "1 year" : "1 month")}",
                Quantity = 1,
                UnitAmount = price.Amount,
                LineTotal = BillingPricing.LineAmount(1, price.Amount, price.Currency),
                SortOrder = 0
            }
        };

        var held = previous.FeatureAdjustments
            .Where(adjustment => adjustment.Status == FeatureAdjustmentStatus.Active)
            .GroupBy(adjustment => adjustment.ApplicationFeatureId)
            .ToDictionary(group => group.Key, group => group.Sum(adjustment => adjustment.Quantity));
        var fits = true;
        var adjustments = new List<TenantFeatureAdjustment>();
        foreach (var feature in features)
        {
            var unit = subscription.PlanPrice!.FeatureExtras.FirstOrDefault(extra => extra.SubscriptionPlanFeatureId == feature.Id);
            if (unit == null || !feature.IsEnabled || feature.IsUnlimited)
                continue;

            var heldNow = held.GetValueOrDefault(feature.ApplicationFeatureId); // what we have now 
            var extra = RenewalExtras.For(heldNow, feature.AdditionalQuantityStep, feature.MaxAdditionalQuantity,
                usageExtras.TryGetValue(feature.ApplicationFeatureId, out var needed) ? needed : null);

            fits &= extra.Fits;
            if (extra.Quantity == 0)
                continue;

            var adjustmentId = Guid.NewGuid();
            var amount = BillingPricing.LineAmount(extra.Quantity, unit.ExtraUnitAmount, price.Currency);
            adjustments.Add(new TenantFeatureAdjustment
            {
                Id = adjustmentId,
                TenantId = organizationId,
                TenantSubscriptionId = subscriptionId,
                ApplicationFeatureId = feature.ApplicationFeatureId,
                Quantity = extra.Quantity,
                UnitPriceSnapshot = unit.ExtraUnitAmount,
                FullPeriodAmount = amount,
                ChargedAmount = amount,
                BillingInvoiceId = invoiceId,
                BillingPlanPriceId = price.Id,
                CreatedAt = now
            });
            var label = SubscriptionPlanCopy.ExtraLabel(feature.ApplicationFeature);
            lines.Add(new BillingInvoiceLine
            {
                Id = Guid.NewGuid(),
                TenantId = organizationId,
                BillingInvoiceId = invoiceId,
                LineType = InvoiceLineType.ExtraUnits,
                ApplicationId = feature.ApplicationId,
                ApplicationFeatureId = feature.ApplicationFeatureId,
                // Says what the charge was worked out from when it differs from what the customer held.
                Description = $"{feature.PlanApplication.Application.Name}, extra {label}"
                    + (extra.Quantity == heldNow ? "" : $" (you held {heldNow}; this plan now allows {extra.Quantity})"),
                Quantity = extra.Quantity,
                UnitAmount = unit.ExtraUnitAmount,
                LineTotal = amount,
                SortOrder = lines.Count,
                TenantFeatureAdjustmentId = adjustmentId
            });
        }

        var total = lines.Sum(line => line.LineTotal);
        var paid = total == 0;
        subscription.Status = paid ? SubscriptionStatus.Active : SubscriptionStatus.Grace;
        foreach (var line in lines)
        {
            line.PeriodStart = terms.PeriodStart;
            line.PeriodEnd = terms.PeriodEnd;
        }
        foreach (var adjustment in adjustments)
        {
            // The customer already uses these, so they work from the first day of the cycle, paid or not.
            adjustment.Status = FeatureAdjustmentStatus.Active;
            adjustment.EffectiveFrom = terms.PeriodStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            adjustment.EffectiveTo = terms.PeriodEnd.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            adjustment.PeriodDays = BillingPeriod.DaysInPeriod(terms.PeriodStart, terms.PeriodEnd);
            adjustment.RemainingDays = adjustment.PeriodDays;
            adjustment.ProrationFactor = 1;
        }
        subscription.FeatureAdjustments = adjustments;

        // The catalog rows were only needed for names; left attached, saving the new rows would insert them again.
        foreach (var planApplication in subscription.PlanApplications)
        {
            planApplication.Application = null!;
            foreach (var feature in planApplication.Features)
                feature.ApplicationFeature = null!;
        }

        var invoice = new BillingInvoice
        {
            Id = invoiceId,
            TenantId = organizationId,
            TenantSubscriptionId = subscriptionId,
            BillingPlanVersionId = version.Id,
            BillingPlanPriceId = price.Id,
            BillingGatewayId = price.BillingGatewayId,
            Kind = InvoiceKind.Renewal,
            Status = paid ? InvoiceStatus.Paid : InvoiceStatus.Open,
            Currency = price.Currency,
            Total = total,
            PlanNameSnapshot = plan.Name,
            VersionNumberSnapshot = version.VersionNumber,
            RegionCodeSnapshot = price.Region.Code,
            IntervalSnapshot = plan.Interval,
            SellerName = parties.SellerName,
            SellerAddress = parties.SellerAddress,
            SellerEmail = parties.SellerEmail,
            PayerName = parties.PayerName,
            PayerAddress = parties.PayerAddress,
            PayerEmail = parties.PayerEmail,
            PeriodStart = terms.PeriodStart,
            PeriodEnd = terms.PeriodEnd,
            IssuedAt = now,
            DueOn = terms.DueOn,
            OriginalDueOn = terms.DueOn,
            PaidAt = paid ? now : null,
            Lines = lines
        };
        return new Result(subscription, invoice, terms, fits);
    }
}

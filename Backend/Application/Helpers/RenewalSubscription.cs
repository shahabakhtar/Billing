using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Helpers;

/// <summary>
/// Renews a subscription in place: its copy of the plan is brought up to date, last cycle's extras end, and the renewal
/// invoice is built with the extras for the new cycle. Nothing here reads or writes the database.
/// </summary>
public static class RenewalSubscription
{
    /// <param name="Added">New rows to save as inserts: copy rows, extras and the invoice with its lines.</param>
    /// <param name="Removed">Copy rows to delete.</param>
    public sealed record Result(
        BillingInvoice Invoice, RenewalTerms Terms,
        decimal PreviousPlanAmount, Currency PreviousCurrency, decimal PlanAmount,
        List<object> Added, List<object> Removed);

    // Held and Quantity are units; PackAmount is the price of one pack of Step units.
    private sealed record ExtraCharge(ProductApplication Application, ApplicationFeature Feature, decimal PackAmount, int Step, int Held, int Quantity);

    /// <param name="subscription">Loaded with its plan copy and extras, and tracked.</param>
    /// <param name="usageExtras">Extras each feature's usage needs, by application feature. Empty when no application reports usage.</param>
    /// <returns>Null when the customer's usage needs more extras than the plan sells; the subscription is then left untouched.</returns>
    public static Result? Renew(
        TenantSubscription subscription,
        string countryCode,
        BillingPlan plan,
        BillingPlanVersion version,
        BillingPlanPrice price,
        IReadOnlyCollection<ProductApplication> applications,
        IReadOnlyDictionary<Guid, int> usageExtras,
        InvoiceParties parties,
        DateTime now)
    {
        var previousExtras = subscription.FeatureAdjustments.Where(adjustment => adjustment.Status == FeatureAdjustmentStatus.Active).ToList();
        var charges = ChargeExtras(version, price, applications, previousExtras, usageExtras);
        if (charges == null)
            return null;

        var terms = RenewalTerms.For(subscription.CurrentPeriodEnd, DateOnly.FromDateTime(now), plan.Interval);
        var previousAmount = subscription.PlanPrice!.Amount;
        var previousCurrency = subscription.PlanPrice.Currency;
        var refreshed = SubscriptionPlanCopy.Refresh(subscription, version, price, plan.Interval, applications);

        var invoiceId = Guid.NewGuid();
        var lines = new List<BillingInvoiceLine> { PlanLine(subscription, invoiceId, plan, price, terms) };
        var adjustments = new List<TenantFeatureAdjustment>();
        foreach (var charge in charges)
        {
            var adjustment = ExtraAdjustment(subscription, invoiceId, price, charge, terms, now);
            adjustments.Add(adjustment);
            lines.Add(ExtraLine(subscription, invoiceId, charge, adjustment, terms, lines.Count));
        }
        var total = lines.Sum(line => line.LineTotal);
        var paid = total == 0;

        foreach (var previous in previousExtras)
            previous.Status = FeatureAdjustmentStatus.Ended;
        subscription.FeatureAdjustments.AddRange(adjustments);
        Update(subscription, countryCode, version, price, terms, paid, now);

        var invoice = BuildInvoice(subscription, invoiceId, plan, version, price, parties, terms, lines, total, paid, now);
        var added = new List<object>(refreshed.Added) { invoice };
        added.AddRange(adjustments);
        return new Result(invoice, terms, previousAmount, previousCurrency, price.Amount, added, refreshed.Removed);
    }

    // The extras to charge for each feature that sells them. Null when usage needs more than a feature allows.
    private static List<ExtraCharge>? ChargeExtras(
        BillingPlanVersion version, BillingPlanPrice price, IReadOnlyCollection<ProductApplication> applications,
        List<TenantFeatureAdjustment> previousExtras, IReadOnlyDictionary<Guid, int> usageExtras)
    {
        var held = previousExtras
            .GroupBy(adjustment => adjustment.ApplicationFeatureId)
            .ToDictionary(group => group.Key, group => group.Sum(adjustment => adjustment.Quantity));

        var charges = new List<ExtraCharge>();
        foreach (var planApplication in version.Applications.OrderBy(item => item.SortOrder))
        {
            var application = applications.First(item => item.Id == planApplication.ApplicationId);
            foreach (var catalogFeature in application.Features.OrderBy(feature => feature.SortOrder))
            {
                var planFeature = planApplication.Features.FirstOrDefault(feature => feature.ApplicationFeatureId == catalogFeature.Id);
                if (planFeature is not { IsEnabled: true, IsUnlimited: false } || planFeature.MaxAdditionalQuantity <= 0)
                    continue;
                var unit = price.FeatureExtras.FirstOrDefault(extra => extra.BillingPlanFeatureId == planFeature.Id);
                if (unit == null)
                    continue;

                var heldNow = held.GetValueOrDefault(catalogFeature.Id);
                var extra = RenewalExtras.For(heldNow, planFeature.AdditionalQuantityStep, planFeature.MaxAdditionalQuantity,
                    usageExtras.TryGetValue(catalogFeature.Id, out var needed) ? needed : null);
                if (!extra.Fits)
                    return null;
                if (extra.Quantity > 0)
                    charges.Add(new ExtraCharge(application, catalogFeature, unit.ExtraPackAmount, planFeature.AdditionalQuantityStep, heldNow, extra.Quantity));
            }
        }
        return charges;
    }

    private static BillingInvoiceLine PlanLine(TenantSubscription subscription, Guid invoiceId, BillingPlan plan, BillingPlanPrice price, RenewalTerms terms) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        BillingInvoiceId = invoiceId,
        LineType = InvoiceLineType.Plan,
        Description = $"{plan.Name} plan, {(plan.Interval == BillingInterval.Yearly ? "1 year" : "1 month")}",
        Quantity = 1,
        UnitAmount = price.Amount,
        LineTotal = BillingPricing.LineAmount(1, price.Amount, price.Currency),
        SortOrder = 0,
        PeriodStart = terms.PeriodStart,
        PeriodEnd = terms.PeriodEnd
    };

    // The customer already uses these extras, so they work from the first day of the cycle, paid or not.
    private static TenantFeatureAdjustment ExtraAdjustment(
        TenantSubscription subscription, Guid invoiceId, BillingPlanPrice price, ExtraCharge charge, RenewalTerms terms, DateTime now)
    {
        var amount = BillingPricing.ExtrasAmount(charge.Quantity, charge.Step, charge.PackAmount, price.Currency);
        var days = BillingPeriod.DaysInPeriod(terms.PeriodStart, terms.PeriodEnd);
        return new TenantFeatureAdjustment
        {
            Id = Guid.NewGuid(),
            TenantId = subscription.TenantId,
            TenantSubscriptionId = subscription.Id,
            ApplicationFeatureId = charge.Feature.Id,
            Quantity = charge.Quantity,
            UnitPriceSnapshot = charge.PackAmount,
            FullPeriodAmount = amount,
            ChargedAmount = amount,
            BillingInvoiceId = invoiceId,
            BillingPlanPriceId = price.Id,
            Status = FeatureAdjustmentStatus.Active,
            EffectiveFrom = terms.PeriodStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            EffectiveTo = terms.PeriodEnd.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            PeriodDays = days,
            RemainingDays = days,
            ProrationFactor = 1,
            CreatedAt = now
        };
    }

    private static BillingInvoiceLine ExtraLine(
        TenantSubscription subscription, Guid invoiceId, ExtraCharge charge, TenantFeatureAdjustment adjustment, RenewalTerms terms, int sortOrder) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        BillingInvoiceId = invoiceId,
        LineType = InvoiceLineType.ExtraUnits,
        ApplicationId = charge.Application.Id,
        ApplicationFeatureId = charge.Feature.Id,
        // Says what the charge was worked out from when it differs from what the customer held.
        Description = SubscriptionPlanCopy.ExtraLineDescription(charge.Application.Name, charge.Feature, charge.Quantity, charge.Step)
            + (charge.Quantity == charge.Held ? ""
                : charge.Quantity > charge.Held ? $" (you held {charge.Held}; your usage needs {charge.Quantity})"
                : $" (you held {charge.Held}; this plan now allows {charge.Quantity})"),
        Quantity = BillingPricing.Packs(charge.Quantity, charge.Step),
        UnitAmount = charge.PackAmount,
        LineTotal = adjustment.ChargedAmount,
        SortOrder = sortOrder,
        PeriodStart = terms.PeriodStart,
        PeriodEnd = terms.PeriodEnd,
        TenantFeatureAdjustmentId = adjustment.Id
    };

    private static void Update(
        TenantSubscription subscription, string countryCode, BillingPlanVersion version, BillingPlanPrice price,
        RenewalTerms terms, bool paid, DateTime now)
    {
        subscription.BillingPlanVersionId = version.Id;
        subscription.BillingPlanPriceId = price.Id;
        subscription.CountryCode = countryCode;
        subscription.Status = paid ? SubscriptionStatus.Active : SubscriptionStatus.Grace;
        // The dates move when the renewal is paid; a free renewal is paid at once.
        if (paid)
        {
            subscription.CurrentPeriodStart = terms.PeriodStart;
            subscription.CurrentPeriodEnd = terms.PeriodEnd;
        }
        subscription.UpdatedAt = now;
    }

    private static BillingInvoice BuildInvoice(
        TenantSubscription subscription, Guid invoiceId, BillingPlan plan, BillingPlanVersion version, BillingPlanPrice price,
        InvoiceParties parties, RenewalTerms terms, List<BillingInvoiceLine> lines, decimal total, bool paid, DateTime now) => new()
    {
        Id = invoiceId,
        TenantId = subscription.TenantId,
        TenantSubscriptionId = subscription.Id,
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
}

using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Helpers;

/// <summary>
/// Builds an organization's first subscription, with its own copy of the plan, and the first invoice for it
/// (see "Subscription snapshot" and "Trial" in the roadmap). Nothing here reads or writes the database.
/// </summary>
public static class FirstSubscription
{
    public sealed record Result(TenantSubscription Subscription, BillingInvoice Invoice, FirstInvoiceTerms Terms);

    /// <param name="version">The plan's current version with its applications and features.</param>
    /// <param name="price">The Cash price chosen, with its extras and region.</param>
    /// <param name="applications">Every application in the plan with its whole feature catalog.</param>
    public static Result Build(
        Guid organizationId,
        string countryCode,
        BillingPlan plan,
        BillingPlanVersion version,
        BillingPlanPrice price,
        IReadOnlyCollection<ProductApplication> applications,
        IReadOnlyCollection<OrganizationExtraRequest> extras,
        InvoiceParties parties,
        DateTime now,
        bool allowTrial = true,
        bool isCurrent = true,
        InvoiceKind kind = InvoiceKind.First,
        (decimal Amount, string Description)? credit = null)
    {
        var subscriptionId = Guid.NewGuid();
        var subscription = new TenantSubscription
        {
            Id = subscriptionId,
            TenantId = organizationId,
            BillingPlanVersionId = version.Id,
            BillingPlanPriceId = price.Id,
            CountryCode = countryCode,
            IsCurrent = isCurrent,
            StartedAt = now,
            CreatedAt = now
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
        var adjustments = new List<TenantFeatureAdjustment>();
        foreach (var extra in extras)
        {
            var (feature, packAmount) = CheckExtra(extra, features, subscription.PlanPrice!);
            var adjustmentId = Guid.NewGuid();
            var amount = BillingPricing.ExtrasAmount(extra.Quantity, feature.AdditionalQuantityStep, packAmount, price.Currency);
            adjustments.Add(new TenantFeatureAdjustment
            {
                Id = adjustmentId,
                TenantId = organizationId,
                TenantSubscriptionId = subscriptionId,
                ApplicationFeatureId = feature.ApplicationFeatureId,
                Quantity = extra.Quantity,
                UnitPriceSnapshot = packAmount,
                FullPeriodAmount = amount,
                ChargedAmount = amount,
                BillingInvoiceId = invoiceId,
                BillingPlanPriceId = price.Id,
                CreatedAt = now
            });
            lines.Add(new BillingInvoiceLine
            {
                Id = Guid.NewGuid(),
                TenantId = organizationId,
                BillingInvoiceId = invoiceId,
                LineType = InvoiceLineType.ExtraUnits,
                ApplicationId = feature.ApplicationId,
                ApplicationFeatureId = feature.ApplicationFeatureId,
                Description = SubscriptionPlanCopy.ExtraLineDescription(
                    feature.PlanApplication.Application.Name, feature.ApplicationFeature, extra.Quantity, feature.AdditionalQuantityStep),
                Quantity = BillingPricing.Packs(extra.Quantity, feature.AdditionalQuantityStep),
                UnitAmount = packAmount,
                LineTotal = amount,
                SortOrder = lines.Count,
                TenantFeatureAdjustmentId = adjustmentId
            });
        }

        if (credit is { Amount: > 0 } unused)
        {
            var discount = Math.Min(unused.Amount, lines.Sum(line => line.LineTotal));
            lines.Add(new BillingInvoiceLine
            {
                Id = Guid.NewGuid(),
                TenantId = organizationId,
                BillingInvoiceId = invoiceId,
                LineType = InvoiceLineType.Credit,
                Description = unused.Description,
                Quantity = 1,
                UnitAmount = -discount,
                LineTotal = -discount,
                SortOrder = lines.Count
            });
        }

        var total = lines.Sum(line => line.LineTotal);
        var trialDays = allowTrial ? version.TrialDays : 0;
        var terms = FirstInvoiceTerms.For(DateOnly.FromDateTime(now), plan.Interval, trialDays, total);
        var paid = terms.InvoiceStatus == InvoiceStatus.Paid;

        subscription.Status = terms.SubscriptionStatus;
        subscription.CurrentPeriodStart = terms.PeriodStart;
        subscription.CurrentPeriodEnd = terms.PeriodEnd;
        subscription.TrialEndsAt = terms.TrialEndsOn?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        foreach (var line in lines)
        {
            line.PeriodStart = terms.PeriodStart;
            line.PeriodEnd = terms.PeriodEnd;
        }
        foreach (var adjustment in adjustments)
        {
            // Extras are usable only once the first invoice is paid, also during a trial.
            adjustment.Status = paid ? FeatureAdjustmentStatus.Active : FeatureAdjustmentStatus.PendingPayment;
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
            Kind = kind,
            Status = terms.InvoiceStatus,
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
        return new Result(subscription, invoice, terms);
    }

    private static (SubscriptionPlanFeature Feature, decimal PackAmount) CheckExtra(
        OrganizationExtraRequest extra, List<SubscriptionPlanFeature> features, SubscriptionPlanPrice price)
    {
        const string key = nameof(CreateOrganizationRequest.Extras);
        var feature = features.FirstOrDefault(item => item.ApplicationFeatureId == extra.ApplicationFeatureId);
        var unit = feature == null ? null : price.FeatureExtras.FirstOrDefault(item => item.SubscriptionPlanFeatureId == feature.Id);
        if (feature == null || unit == null)
            throw new UserVisibleException("This plan doesn't sell extras for one of the chosen features.", key: key);

        var label = $"{feature.PlanApplication.Application.Name} {SubscriptionPlanCopy.ExtraLabel(feature.ApplicationFeature)}";
        if (extra.Quantity <= 0)
            throw new UserVisibleException($"Enter how many extra {label} to add.", key: key);
        if (extra.Quantity % feature.AdditionalQuantityStep != 0)
            throw new UserVisibleException($"Extra {label} come in packs of {feature.AdditionalQuantityStep}.", key: key);
        if (extra.Quantity > feature.MaxAdditionalQuantity)
            throw new UserVisibleException($"This plan allows at most {feature.MaxAdditionalQuantity} extra {label}.", key: key);
        return (feature, unit.ExtraPackAmount);
    }
}

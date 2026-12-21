using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Helpers;

/// <summary>
/// Builds the Extras invoice for extra units bought in the middle of a billing period (T44 in the roadmap), priced
/// from the subscription's own copy of the plan for the days left. Nothing here reads or writes the database.
/// </summary>
public static class ExtrasPurchase
{
    public const int DaysToPay = 1;
    public const string NoDaysLeftMessage = "No days are left in this billing period, so extras can't be bought for it.";
    public const string NothingChosenMessage = "Choose at least one pack of extras to buy.";

    public sealed record Result(BillingInvoice Invoice, List<TenantFeatureAdjustment> Extras);

    /// <param name="subscription">The Active subscription, loaded with its plan copy and its extras.</param>
    public static Result Build(
        TenantSubscription subscription,
        IReadOnlyCollection<OrganizationExtraRequest> extras,
        InvoiceParties parties,
        DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var periodStart = subscription.CurrentPeriodStart;
        var periodEnd = subscription.CurrentPeriodEnd;
        var periodDays = BillingPeriod.DaysInPeriod(periodStart, periodEnd);
        var daysLeft = BillingPeriod.DaysLeft(periodStart, periodEnd, today);
        if (daysLeft == 0)
            throw new UserVisibleException(NoDaysLeftMessage);
        if (extras.Count == 0)
            throw new UserVisibleException(NothingChosenMessage, key: ErrorKey);

        var price = subscription.PlanPrice!;
        var invoiceId = Guid.NewGuid();
        var lines = new List<BillingInvoiceLine>();
        var adjustments = new List<TenantFeatureAdjustment>();
        foreach (var extra in extras)
        {
            var (feature, packAmount) = CheckExtra(subscription, extra);
            var step = feature.AdditionalQuantityStep;
            var packs = BillingPricing.Packs(extra.Quantity, step);
            var proratedPackAmount = BillingPricing.Prorate(packAmount, daysLeft, periodDays, price.Currency);
            var amount = BillingPricing.LineAmount(packs, proratedPackAmount, price.Currency);
            var adjustmentId = Guid.NewGuid();
            adjustments.Add(new TenantFeatureAdjustment
            {
                Id = adjustmentId,
                TenantId = subscription.TenantId,
                TenantSubscriptionId = subscription.Id,
                ApplicationFeatureId = feature.ApplicationFeatureId,
                Quantity = extra.Quantity,
                UnitPriceSnapshot = packAmount,
                FullPeriodAmount = BillingPricing.ExtrasAmount(extra.Quantity, step, packAmount, price.Currency),
                ChargedAmount = amount,
                // Moved to the payment date when the invoice is paid; until then the extra is not usable.
                EffectiveFrom = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                EffectiveTo = periodEnd.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                PeriodDays = periodDays,
                RemainingDays = daysLeft,
                ProrationFactor = Math.Round((decimal)daysLeft / periodDays, 6),
                Status = FeatureAdjustmentStatus.PendingPayment,
                BillingInvoiceId = invoiceId,
                BillingPlanPriceId = subscription.BillingPlanPriceId,
                CreatedAt = now
            });
            lines.Add(new BillingInvoiceLine
            {
                Id = Guid.NewGuid(),
                TenantId = subscription.TenantId,
                BillingInvoiceId = invoiceId,
                LineType = InvoiceLineType.ExtraUnits,
                ApplicationId = feature.ApplicationId,
                ApplicationFeatureId = feature.ApplicationFeatureId,
                Description = SubscriptionPlanCopy.ExtraLineDescription(
                    feature.PlanApplication.Application.Name, feature.ApplicationFeature, extra.Quantity, step) + $", {daysLeft} of {periodDays} days",
                Quantity = packs,
                UnitAmount = proratedPackAmount,
                LineTotal = amount,
                PeriodStart = today,
                PeriodEnd = periodEnd,
                SortOrder = lines.Count,
                TenantFeatureAdjustmentId = adjustmentId
            });
        }

        // Paid after the period ends, an extra would cover no days at all.
        var dueOn = Min(today.AddDays(DaysToPay), BillingPeriod.LastDay(periodEnd));
        var version = subscription.BillingPlanVersion;
        var invoice = new BillingInvoice
        {
            Id = invoiceId,
            TenantId = subscription.TenantId,
            TenantSubscriptionId = subscription.Id,
            BillingPlanVersionId = subscription.BillingPlanVersionId,
            BillingPlanPriceId = subscription.BillingPlanPriceId,
            BillingGatewayId = price.BillingGatewayId,
            Kind = InvoiceKind.Extras,
            Status = InvoiceStatus.Open,
            Currency = price.Currency,
            Total = lines.Sum(line => line.LineTotal),
            PlanNameSnapshot = version.Plan.Name,
            VersionNumberSnapshot = version.VersionNumber,
            RegionCodeSnapshot = price.Region.Code,
            IntervalSnapshot = price.Interval,
            SellerName = parties.SellerName,
            SellerAddress = parties.SellerAddress,
            SellerEmail = parties.SellerEmail,
            PayerName = parties.PayerName,
            PayerAddress = parties.PayerAddress,
            PayerEmail = parties.PayerEmail,
            PeriodStart = today,
            PeriodEnd = periodEnd,
            IssuedAt = now,
            DueOn = dueOn,
            OriginalDueOn = dueOn,
            Lines = lines
        };
        return new Result(invoice, adjustments);
    }

    #region Private helpers

    private const string ErrorKey = nameof(CreateOrganizationRequest.Extras);

    private static (SubscriptionPlanFeature Feature, decimal PackAmount) CheckExtra(TenantSubscription subscription, OrganizationExtraRequest extra)
    {
        var feature = subscription.PlanApplications
            .SelectMany(application => application.Features)
            .FirstOrDefault(item => item.ApplicationFeatureId == extra.ApplicationFeatureId);
        var unit = feature == null ? null : subscription.PlanPrice!.FeatureExtras.FirstOrDefault(item => item.SubscriptionPlanFeatureId == feature.Id);
        if (feature == null || unit == null)
            throw new UserVisibleException("This plan doesn't sell extras for one of the chosen features.", key: ErrorKey);

        var label = $"{feature.PlanApplication.Application.Name} {SubscriptionPlanCopy.ExtraLabel(feature.ApplicationFeature)}";
        if (extra.Quantity <= 0)
            throw new UserVisibleException($"Enter how many extra {label} to add.", key: ErrorKey);
        if (extra.Quantity % feature.AdditionalQuantityStep != 0)
            throw new UserVisibleException($"Extra {label} come in packs of {feature.AdditionalQuantityStep}.", key: ErrorKey);

        var allowed = feature.MaxAdditionalQuantity - HeldOrWaiting(subscription, feature.ApplicationFeatureId);
        if (extra.Quantity > allowed)
            throw new UserVisibleException($"This plan allows at most {Math.Max(0, allowed)} more extra {label}.", key: ErrorKey);
        return (feature, unit.ExtraPackAmount);
    }

    private static DateOnly Min(DateOnly first, DateOnly second) => first < second ? first : second;

    private static int HeldOrWaiting(TenantSubscription subscription, Guid applicationFeatureId)
        => subscription.FeatureAdjustments
            .Where(adjustment => adjustment.ApplicationFeatureId == applicationFeatureId
                && adjustment.Status is FeatureAdjustmentStatus.Active or FeatureAdjustmentStatus.PendingPayment)
            .Sum(adjustment => adjustment.Quantity);

    #endregion
}

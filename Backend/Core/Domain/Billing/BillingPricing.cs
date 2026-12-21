using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>A feature's limits as copied from the plan. Quantity is empty for on/off and unlimited features.</summary>
public readonly record struct FeatureLimit(int? Quantity, bool IsUnlimited, int MaxAdditionalQuantity, int AdditionalQuantityStep);

/// <summary>Extra units to bill, in whole packs. Fits is false when they exceed the plan's maximum extra.</summary>
public readonly record struct ExtraUnits(int Units, bool Fits);

/// <summary>How a plan-change credit is used: a negative line on the new invoice, or a balance entry when it is not smaller than the invoice.</summary>
public readonly record struct CreditUse(decimal CreditLine, decimal Balance);

/// <summary>Every result is rounded per line for its currency; an invoice total is the sum of its rounded lines.</summary>
public static class BillingPricing
{
    public static ExtraUnits ExtraUnitsFor(FeatureLimit limit, int usage)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(usage);
        if (limit.IsUnlimited || limit.Quantity is not int included)
            return new ExtraUnits(0, true);

        var over = usage - included;
        if (over <= 0)
            return new ExtraUnits(0, true);

        var step = Math.Max(1, limit.AdditionalQuantityStep);
        var units = (over + step - 1) / step * step;
        return new ExtraUnits(units, units <= limit.MaxAdditionalQuantity);
    }

    /// <summary>The extra price is the price of one pack of <paramref name="step"/> units (decided 2026-12-21); a part pack counts as a whole one.</summary>
    public static int Packs(int units, int step)
    {
        step = Math.Max(1, step);
        return (Math.Max(0, units) + step - 1) / step;
    }

    public static decimal ExtrasAmount(int units, int step, decimal packAmount, Currency currency) =>
        LineAmount(Packs(units, step), packAmount, currency);

    public static decimal LineAmount(int quantity, decimal unitAmount, Currency currency) =>
        CurrencyRules.Round(quantity * unitAmount, currency);

    public static decimal Prorate(decimal fullAmount, int daysLeft, int daysInPeriod, Currency currency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(daysInPeriod);
        var days = Math.Clamp(daysLeft, 0, daysInPeriod);
        return CurrencyRules.Round(fullAmount * days / daysInPeriod, currency);
    }

    /// <summary>Unused share of a paid amount that covered [coveredFrom, coveredTo), counted from the change date.</summary>
    public static decimal Credit(decimal paidAmount, DateOnly coveredFrom, DateOnly coveredTo, DateOnly changeDate, Currency currency) =>
        Prorate(
            paidAmount,
            BillingPeriod.DaysLeft(coveredFrom, coveredTo, changeDate),
            BillingPeriod.DaysInPeriod(coveredFrom, coveredTo),
            currency);

    public static CreditUse UseCredit(decimal credit, decimal newInvoiceTotal) =>
        credit < newInvoiceTotal ? new CreditUse(-credit, 0m) : new CreditUse(0m, credit);

    public static BillingPlanPrice? CashPrice(BillingPlanVersion version, Guid regionId) =>
        version.Prices.FirstOrDefault(price => price.IsActive && price.BillingRegionId == regionId && price.Gateway.IsCash && price.Gateway.IsActive);

    public static BillingPlanPrice? PolarPrice(BillingPlanVersion version, Guid regionId) =>
        version.Prices.FirstOrDefault(price => price.IsActive && price.BillingRegionId == regionId && price.Gateway.Code == BillingGateways.Polar && price.Gateway.IsActive);
}

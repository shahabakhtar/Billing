using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>
/// The unused-days credit when a plan change cancels the current subscription, discounted straight off the
/// new invoice and forfeited past that (see "Changing plan" in the roadmap). Only an Active subscription has a
/// paid, unused period to credit from: Trialing was never paid, and Grace means the current period is itself unpaid.
/// The plan and each extra are prorated on their own paid period, not a single one for the whole subscription,
/// since a mid-period extra purchase (T44) pays for a shorter period than the plan it was added to.
/// </summary>
public static class PlanChangeCredit
{
    public static decimal For(
        SubscriptionStatus status, DateOnly today,
        decimal planAmount, DateOnly planPeriodStart, DateOnly planPeriodEnd,
        IEnumerable<(decimal Amount, DateOnly EffectiveFrom, DateOnly EffectiveTo)>? extras = null)
    {
        if (status != SubscriptionStatus.Active)
            return 0;
        var total = ForLine(planAmount, planPeriodStart, planPeriodEnd, today);
        foreach (var extra in extras ?? [])
            total += ForLine(extra.Amount, extra.EffectiveFrom, extra.EffectiveTo, today);
        return Math.Round(total, 2);
    }

    /// <summary>
    /// One line's own share: unused days of its own paid period, not the whole subscription's.
    /// A mid-period extra is paid a day or more after it was priced, so its window is shorter than the days it was
    /// charged for; passing pricedDays divides by those, so it is never credited above the daily rate it was bought at.
    /// </summary>
    public static decimal ForLine(decimal amount, DateOnly start, DateOnly end, DateOnly today, int? pricedDays = null)
    {
        var periodDays = pricedDays ?? BillingPeriod.DaysInPeriod(start, end);
        if (periodDays <= 0)
            return 0;
        var remainingDays = BillingPeriod.DaysLeft(start, end, today);
        return amount * remainingDays / periodDays;
    }
}

using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>The dates of a renewal: the next cycle starts where the last one ended, and its invoice is due after the grace days.</summary>
public sealed record RenewalTerms(DateOnly PeriodStart, DateOnly PeriodEnd, DateOnly DueOn, DateOnly PayableUntil)
{
    public const int GraceDays = BillingPeriod.DaysToPay;

    public static RenewalTerms For(DateOnly previousPeriodEnd, DateOnly today, BillingInterval interval)
    {
        var dueOn = today.AddDays(GraceDays);
        return new(previousPeriodEnd, BillingPeriod.NextStart(previousPeriodEnd, interval), dueOn, BillingPeriod.PayableUntil(dueOn));
    }
}

using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>
/// Period dates in UTC. A period runs from its start to the next period's start (exclusive);
/// screens show <see cref="LastDay"/>.
/// </summary>
public static class BillingPeriod
{
    // Monthly length is taken from the start's month only, with February counted as 30 (decided 2026-12-09).
    public static DateOnly NextStart(DateOnly start, BillingInterval interval) => interval switch
    {
        BillingInterval.Monthly => start.AddDays(MonthLength(start.Month)),
        BillingInterval.Yearly => start.AddDays(ContainsLeapDay(start) ? 366 : 365),
        _ => throw new ArgumentOutOfRangeException(nameof(interval), interval, null)
    };

    public static int DaysInPeriod(DateOnly start, DateOnly end) => end.DayNumber - start.DayNumber;

    /// <summary>Days from <paramref name="today"/> (counted) to the end, never more than the period nor less than 0.</summary>
    public static int DaysLeft(DateOnly start, DateOnly end, DateOnly today)
    {
        var from = today < start ? start : today;
        return Math.Max(0, end.DayNumber - from.DayNumber);
    }

    public static DateOnly LastDay(DateOnly end) => end.AddDays(-1);

    /// <summary>Days from issue to the due date of a renewal, and of a first invoice with no trial.</summary>
    public const int DaysToPay = 7;

    /// <summary>The last day an unpaid invoice can still be paid: its due date. Late payment is not supported yet.</summary>
    public static DateOnly PayableUntil(DateOnly dueOn) => dueOn;

    public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private static int MonthLength(int month) => month switch
    {
        2 or 4 or 6 or 9 or 11 => 30,
        _ => 31
    };

    // Whether the year from start (366 days, so a 29 February just before the same date next year counts) includes a 29 February.
    private static bool ContainsLeapDay(DateOnly start)
    {
        var end = start.AddDays(366);
        for (var year = start.Year; year <= end.Year; year++)
        {
            if (!DateTime.IsLeapYear(year))
                continue;
            var leapDay = new DateOnly(year, 2, 29);
            if (leapDay >= start && leapDay < end)
                return true;
        }
        return false;
    }
}

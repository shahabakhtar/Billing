namespace Billing.Core.Domain.Billing;

/// <summary>
/// How far an invoice's due date can be moved. The limit counts from the first invoice's due date, so a reissued
/// invoice (which keeps that original date) can never gain more than <see cref="MaxExtraDays"/> in total.
/// </summary>
public static class InvoiceDueDates
{
    public const int MaxExtraDays = 7;

    public const string PassedMessage = "The due date has already passed, so it can't be changed.";
    public const string DaysMessage = "Choose between 1 and 7 days.";
    public const string BeyondLimitMessage = "The due date can be moved at most 7 days after the original due date.";
    public const string BeforeDueMessage = "The new due date can't be earlier than this invoice's due date.";

    public static DateOnly Latest(DateOnly originalDueOn) => originalDueOn.AddDays(MaxExtraDays);

    /// <returns>An error message, or null when the invoice can be extended by <paramref name="days"/>.</returns>
    public static string? CheckExtension(DateOnly dueOn, DateOnly originalDueOn, int days, DateOnly today)
    {
        if (today > dueOn)
            return PassedMessage;
        if (days is < 1 or > MaxExtraDays)
            return DaysMessage;
        return dueOn.AddDays(days) > Latest(originalDueOn) ? BeyondLimitMessage : null;
    }

    /// <returns>An error message, or null when <paramref name="newDueOn"/> is allowed for the replacement invoice.</returns>
    public static string? CheckReplacementDueDate(DateOnly previousDueOn, DateOnly originalDueOn, DateOnly newDueOn)
    {
        if (newDueOn < previousDueOn)
            return BeforeDueMessage;
        return newDueOn > Latest(originalDueOn) ? BeyondLimitMessage : null;
    }
}

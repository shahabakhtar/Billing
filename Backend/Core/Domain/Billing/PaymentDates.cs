namespace Billing.Core.Domain.Billing;

/// <summary>Which payment dates an invoice accepts.</summary>
public static class PaymentDates
{
    public const string RequiredMessage = "Enter the payment date.";
    public const string FutureMessage = "The payment date can't be in the future.";
    public const string BeforeIssueMessage = "The payment date can't be before the invoice was issued.";

    public static string TooLateMessage(DateOnly payableUntil)
        => $"This invoice could only be paid until {payableUntil.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)}.";

    /// <returns>Why the date is refused, or null when it is accepted.</returns>
    public static string? Check(DateOnly paidOn, DateOnly issuedOn, DateOnly payableUntil, DateOnly today)
    {
        if (paidOn > today)
            return FutureMessage;
        if (paidOn < issuedOn)
            return BeforeIssueMessage;
        return paidOn > payableUntil ? TooLateMessage(payableUntil) : null;
    }
}

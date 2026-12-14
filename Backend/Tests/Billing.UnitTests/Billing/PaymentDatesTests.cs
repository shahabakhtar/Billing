using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class PaymentDatesTests
{
    private static readonly DateOnly Issued = new(2026, 12, 1);
    private static readonly DateOnly PayableUntil = new(2027, 1, 14);
    private static readonly DateOnly Today = new(2026, 12, 20);

    [Theory]
    [InlineData("2026-12-01")]
    [InlineData("2026-12-20")]
    public void ADateFromTheIssueDayToToday_IsAccepted(string paidOn)
        => Assert.Null(PaymentDates.Check(DateOnly.Parse(paidOn), Issued, PayableUntil, Today));

    [Theory]
    [InlineData("2026-12-21", PaymentDates.FutureMessage)]
    [InlineData("2026-11-30", PaymentDates.BeforeIssueMessage)]
    public void ADateOutsideThem_IsRefused(string paidOn, string message)
        => Assert.Equal(message, PaymentDates.Check(DateOnly.Parse(paidOn), Issued, PayableUntil, Today));

    [Fact]
    public void ADateAfterTheLastPayableDay_IsRefused_ButThatDayIsAccepted()
    {
        var later = new DateOnly(2027, 2, 1);

        Assert.Null(PaymentDates.Check(PayableUntil, Issued, PayableUntil, later));
        Assert.Equal("This invoice could only be paid until 14 Jan 2027.", PaymentDates.Check(PayableUntil.AddDays(1), Issued, PayableUntil, later));
    }

    [Fact]
    public void PayableUntil_IsOneIntervalFromTheDueDate()
        => Assert.Equal(new DateOnly(2027, 1, 14), BillingPeriod.PayableUntil(new DateOnly(2026, 12, 15), BillingInterval.Monthly));
}

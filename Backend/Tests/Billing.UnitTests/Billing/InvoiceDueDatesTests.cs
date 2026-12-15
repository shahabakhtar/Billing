using Billing.Core.Domain.Billing;

namespace Billing.UnitTests.Billing;

public class InvoiceDueDatesTests
{
    private static readonly DateOnly Original = new(2026, 12, 27);

    [Fact]
    public void TheLatestDueDate_IsSevenDaysAfterTheOriginal()
        => Assert.Equal(new DateOnly(2027, 1, 3), InvoiceDueDates.Latest(Original));

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void AnExtensionOfOneToSevenDays_IsAllowed_OnADueDateThatHasNotBeenMoved(int days)
        => Assert.Null(InvoiceDueDates.CheckExtension(Original, Original, days, Original));

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(-1)]
    public void ADayCountOutsideOneToSeven_IsRefused(int days)
        => Assert.Equal(InvoiceDueDates.DaysMessage, InvoiceDueDates.CheckExtension(Original, Original, days, Original));

    [Fact]
    public void OnTheDueDate_AnExtensionIsAllowed_TheNextDayItIsNot()
    {
        Assert.Null(InvoiceDueDates.CheckExtension(Original, Original, 3, Original));
        Assert.Equal(InvoiceDueDates.PassedMessage, InvoiceDueDates.CheckExtension(Original, Original, 3, Original.AddDays(1)));
    }

    [Fact]
    public void AnExtensionCannotPassSevenDaysAfterTheOriginal_EvenWhenTheDueDateWasAlreadyMoved()
    {
        var moved = Original.AddDays(5);

        Assert.Null(InvoiceDueDates.CheckExtension(moved, Original, 2, Original));
        Assert.Equal(InvoiceDueDates.BeyondLimitMessage, InvoiceDueDates.CheckExtension(moved, Original, 3, Original));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void AReplacementDueDate_IsBetweenThePreviousDueDateAndTheLimit(int days, bool allowed)
    {
        var previous = Original.AddDays(2);

        var error = InvoiceDueDates.CheckReplacementDueDate(previous, Original, previous.AddDays(days));

        Assert.Equal(allowed, error == null);
    }

    [Fact]
    public void AReplacementDueDate_CannotBeEarlierThanThePreviousOne()
        => Assert.Equal(InvoiceDueDates.BeforeDueMessage,
            InvoiceDueDates.CheckReplacementDueDate(Original, Original, Original.AddDays(-1)));
}

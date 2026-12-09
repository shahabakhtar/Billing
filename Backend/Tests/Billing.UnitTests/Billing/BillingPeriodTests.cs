using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class BillingPeriodTests
{
    [Theory]
    [InlineData("2027-01-15", "2027-02-15")]
    [InlineData("2027-02-15", "2027-03-17")]
    [InlineData("2028-02-15", "2028-03-16")]
    [InlineData("2027-03-17", "2027-04-17")]
    [InlineData("2027-04-17", "2027-05-17")]
    [InlineData("2027-01-31", "2027-03-03")]
    [InlineData("2027-04-30", "2027-05-30")]
    [InlineData("2027-12-31", "2028-01-31")]
    [InlineData("2027-02-28", "2027-03-30")]
    public void Monthly_AddsTheStartMonthsDays_WithFebruaryAs30(string start, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected), BillingPeriod.NextStart(DateOnly.Parse(start), BillingInterval.Monthly));
    }

    [Theory]
    [InlineData("2027-01-01", "2028-01-01")]
    [InlineData("2027-06-01", "2028-06-01")]
    [InlineData("2027-03-01", "2028-03-01")]
    [InlineData("2027-02-28", "2028-02-28")]
    [InlineData("2028-01-01", "2029-01-01")]
    [InlineData("2028-02-29", "2029-03-01")]
    [InlineData("2028-03-01", "2029-03-01")]
    public void Yearly_Adds365_Or366WhenTheYearContains29February(string start, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected), BillingPeriod.NextStart(DateOnly.Parse(start), BillingInterval.Yearly));
    }

    [Fact]
    public void AMonthlyChain_FollowsTheRule_ForTwoYears()
    {
        var start = new DateOnly(2027, 1, 15);
        for (var i = 0; i < 24; i++)
        {
            var next = BillingPeriod.NextStart(start, BillingInterval.Monthly);
            Assert.Equal(start.Month == 2 ? 30 : DateTime.DaysInMonth(2027, start.Month), BillingPeriod.DaysInPeriod(start, next));
            start = next;
        }
    }

    [Theory]
    [InlineData("2027-01-01", "2027-02-01", 31)]
    [InlineData("2027-02-15", "2027-03-17", 30)]
    public void DaysInPeriod_IsEndMinusStart(string start, string end, int expected)
    {
        Assert.Equal(expected, BillingPeriod.DaysInPeriod(DateOnly.Parse(start), DateOnly.Parse(end)));
    }

    [Theory]
    [InlineData("2027-01-01", 31)]
    [InlineData("2027-01-20", 12)]
    [InlineData("2027-01-31", 1)]
    [InlineData("2027-02-01", 0)]
    [InlineData("2027-03-10", 0)]
    [InlineData("2026-12-20", 31)]
    public void DaysLeft_CountsToday_AndStaysWithinThePeriod(string today, int expected)
    {
        Assert.Equal(expected, BillingPeriod.DaysLeft(new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1), DateOnly.Parse(today)));
    }

    [Fact]
    public void LastDay_IsTheDayBeforeTheStoredEnd()
    {
        Assert.Equal(new DateOnly(2027, 1, 31), BillingPeriod.LastDay(new DateOnly(2027, 2, 1)));
    }

    [Fact]
    public void Today_IsTheUtcDate()
    {
        var clock = new FixedClock(new DateTimeOffset(2027, 1, 31, 22, 0, 0, TimeSpan.FromHours(-5)));

        Assert.Equal(new DateOnly(2027, 2, 1), BillingPeriod.Today(clock));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}

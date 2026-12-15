using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class RenewalExtrasTests
{
    [Theory]
    // held, step, max, charged
    [InlineData(10, 5, 10, 10)]
    [InlineData(10, 5, 5, 5)]
    [InlineData(10, 5, 6, 5)]
    [InlineData(10, 5, 4, 0)]
    [InlineData(15, 10, 100, 10)]
    [InlineData(100, 5, 100, 100)]
    [InlineData(0, 5, 10, 0)]
    [InlineData(7, 1, 10, 7)]
    public void HeldExtras_AreKept_ButLoweredToWholePacksWithinTheMaximum(int held, int step, int max, int charged)
    {
        var result = RenewalExtras.For(held, step, max);

        Assert.Equal(charged, result.Quantity);
        Assert.True(result.Fits);
    }

    [Theory]
    // held, step, max, needed by usage, charged
    [InlineData(10, 5, 5, 2, 5)]
    [InlineData(0, 5, 10, 3, 5)]
    [InlineData(15, 10, 100, 12, 20)]
    [InlineData(10, 5, 10, 0, 10)]
    public void UsageNeedingMore_RaisesTheExtras_RoundedUpToWholePacks(int held, int step, int max, int needed, int charged)
        => Assert.Equal(charged, RenewalExtras.For(held, step, max, needed).Quantity);

    [Theory]
    [InlineData(10, 5, 5, 6)]
    [InlineData(0, 5, 10, 11)]
    public void UsageNeedingMoreThanThePlanSells_DoesNotFit(int held, int step, int max, int needed)
        => Assert.False(RenewalExtras.For(held, step, max, needed).Fits);

    [Fact]
    public void ARenewalStartsWhereTheLastCycleEnded_AndIsDueAfterTheGraceDays()
    {
        var terms = RenewalTerms.For(new DateOnly(2027, 1, 14), new DateOnly(2027, 1, 14), BillingInterval.Monthly);

        Assert.Equal(new DateOnly(2027, 1, 14), terms.PeriodStart);
        Assert.Equal(new DateOnly(2027, 2, 14), terms.PeriodEnd);
        Assert.Equal(new DateOnly(2027, 1, 21), terms.DueOn);
        Assert.Equal(new DateOnly(2027, 2, 20), terms.PayableUntil);
    }
}

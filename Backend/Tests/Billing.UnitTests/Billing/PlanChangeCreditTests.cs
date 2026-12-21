using Billing.Core.Domain.Billing;

namespace Billing.UnitTests.Billing;

public class PlanChangeCreditTests
{
    [Fact]
    public void ALine_IsCreditedForTheUnusedShareOfItsOwnPeriod()
        => Assert.Equal(500m, PlanChangeCredit.ForLine(1_000m, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 6)));

    // Bought on 20 Jan for the 7 days left, paid on 21 Jan: its window is 6 days, but it was priced for 7.
    [Fact]
    public void AnExtraBoughtMidPeriod_IsCreditedAtTheDailyRateItWasBoughtAt()
    {
        var credit = PlanChangeCredit.ForLine(
            700m, new DateOnly(2027, 1, 21), new DateOnly(2027, 1, 27), new DateOnly(2027, 1, 24), pricedDays: 7);

        Assert.Equal(300m, credit);
    }

    [Fact]
    public void NothingIsLeft_AfterTheEndOfThePeriod()
        => Assert.Equal(0m, PlanChangeCredit.ForLine(700m, new DateOnly(2027, 1, 21), new DateOnly(2027, 1, 27), new DateOnly(2027, 1, 27), pricedDays: 7));
}

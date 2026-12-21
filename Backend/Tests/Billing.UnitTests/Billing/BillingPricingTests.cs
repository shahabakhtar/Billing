using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class BillingPricingTests
{
    private static readonly FeatureLimit Users = new(Quantity: 20, IsUnlimited: false, MaxAdditionalQuantity: 10, AdditionalQuantityStep: 5);

    // The extra price is the price of one pack of the step: 20 users in packs of 10 at PKR 400 a pack cost 800.
    [Theory]
    [InlineData(20, 10, 400, 2, 800)]
    [InlineData(10, 10, 400, 1, 400)]
    [InlineData(3, 1, 400, 3, 1200)]
    [InlineData(0, 10, 400, 0, 0)]
    public void Extras_ArePricedPerPack(int units, int step, decimal packAmount, int packs, decimal amount)
    {
        Assert.Equal(packs, BillingPricing.Packs(units, step));
        Assert.Equal(amount, BillingPricing.ExtrasAmount(units, step, packAmount, Currency.PKR));
    }

    [Fact]
    public void APartPack_CountsAsAWholeOne()
        => Assert.Equal(1, BillingPricing.Packs(5, 10));

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(18, 0, true)]
    [InlineData(20, 0, true)]
    [InlineData(21, 5, true)]
    [InlineData(23, 5, true)]
    [InlineData(25, 5, true)]
    [InlineData(26, 10, true)]
    [InlineData(30, 10, true)]
    [InlineData(31, 15, false)]
    public void ExtraUnits_AreBilledInWholePacks_WithinTheMaximum(int usage, int units, bool fits)
    {
        Assert.Equal(new ExtraUnits(units, fits), BillingPricing.ExtraUnitsFor(Users, usage));
    }

    [Fact]
    public void AnUnlimitedFeature_NeverHasExtras_AndAlwaysFits()
    {
        var unlimited = new FeatureLimit(null, IsUnlimited: true, 0, 1);

        Assert.Equal(new ExtraUnits(0, true), BillingPricing.ExtraUnitsFor(unlimited, 100_000));
    }

    [Fact]
    public void AFeatureWithoutExtras_DoesNotFitAboveItsQuantity()
    {
        var projects = new FeatureLimit(50, false, 0, 1);

        Assert.Equal(new ExtraUnits(0, true), BillingPricing.ExtraUnitsFor(projects, 50));
        Assert.Equal(new ExtraUnits(1, false), BillingPricing.ExtraUnitsFor(projects, 51));
    }

    [Fact]
    public void NegativeUsage_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BillingPricing.ExtraUnitsFor(Users, -1));
    }

    [Theory]
    [InlineData(Currency.PKR, 10, 300, 3000)]
    [InlineData(Currency.USD, 3, 2.995, 8.99)]
    [InlineData(Currency.AED, 1, 10.005, 10.01)]
    public void ALineAmount_IsQuantityTimesPrice_Rounded(Currency currency, int quantity, decimal unitAmount, decimal expected)
    {
        Assert.Equal(expected, BillingPricing.LineAmount(quantity, unitAmount, currency));
    }

    [Theory]
    [InlineData(1500, 12, 30, Currency.PKR, 600)]
    [InlineData(1500, 30, 30, Currency.PKR, 1500)]
    [InlineData(1500, 0, 30, Currency.PKR, 0)]
    [InlineData(1500, 45, 30, Currency.PKR, 1500)]
    [InlineData(1000, 1, 31, Currency.PKR, 32)]
    [InlineData(10, 1, 3, Currency.USD, 3.33)]
    [InlineData(10, 2, 3, Currency.USD, 6.67)]
    public void Proration_IsTheShareOfDaysLeft_Rounded(decimal full, int daysLeft, int days, Currency currency, decimal expected)
    {
        Assert.Equal(expected, BillingPricing.Prorate(full, daysLeft, days, currency));
    }

    [Fact]
    public void AnEmptyPeriod_CannotBeProrated()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BillingPricing.Prorate(100, 0, 0, Currency.PKR));
    }

    [Fact]
    public void Credit_CountsPlanAndExtras_EachOverItsOwnDays()
    {
        var periodStart = new DateOnly(2027, 1, 1);
        var periodEnd = new DateOnly(2027, 1, 31);
        var changeDate = new DateOnly(2027, 1, 19);

        var plan = BillingPricing.Credit(5000m, periodStart, periodEnd, changeDate, Currency.PKR);
        var extras = BillingPricing.Credit(900m, new DateOnly(2027, 1, 10), periodEnd, changeDate, Currency.PKR);

        Assert.Equal(2000m, plan);
        Assert.Equal(514m, extras);
    }

    [Fact]
    public void Credit_NeverExceedsWhatWasPaid()
    {
        var credit = BillingPricing.Credit(5000m, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), new DateOnly(2026, 12, 1), Currency.PKR);

        Assert.Equal(5000m, credit);
    }

    [Fact]
    public void RepeatedPlanChanges_CreditOnlyWhatWasPaid_AndNoMoneyIsCreatedOrLost()
    {
        var aStart = new DateOnly(2027, 1, 1);
        var aEnd = BillingPeriod.NextStart(aStart, BillingInterval.Monthly);
        const decimal aPaid = 5000m;

        var bStart = new DateOnly(2027, 1, 10);
        var bEnd = BillingPeriod.NextStart(bStart, BillingInterval.Monthly);
        var creditFromA = BillingPricing.Credit(aPaid, aStart, aEnd, bStart, Currency.PKR);
        var bUse = BillingPricing.UseCredit(creditFromA, 10000m);
        var bPaid = 10000m + bUse.CreditLine;

        var cStart = new DateOnly(2027, 1, 15);
        var creditFromB = BillingPricing.Credit(bPaid, bStart, bEnd, cStart, Currency.PKR);
        var cUse = BillingPricing.UseCredit(creditFromB, 12000m);
        var cPaid = 12000m + cUse.CreditLine;

        Assert.Equal(3548m, creditFromA);
        Assert.Equal(6452m, bPaid);
        Assert.Equal(5411m, creditFromB);
        Assert.Equal(6589m, cPaid);
        Assert.True(creditFromA <= aPaid && creditFromB <= bPaid);
        Assert.Equal(5000m + 10000m + 12000m - creditFromA - creditFromB, aPaid + bPaid + cPaid);
    }

    [Fact]
    public void AChangeBeforePaying_ReturnsTheCreditToTheBalance()
    {
        var aStart = new DateOnly(2027, 1, 1);
        var aEnd = BillingPeriod.NextStart(aStart, BillingInterval.Monthly);
        const decimal aPaid = 5000m;

        var creditFromA = BillingPricing.Credit(aPaid, aStart, aEnd, new DateOnly(2027, 1, 10), Currency.PKR);
        var bUse = BillingPricing.UseCredit(creditFromA, 10000m);
        // B's invoice is cancelled unpaid when the customer changes to C: B gives no credit, and its credit line returns to the balance.
        var balance = -bUse.CreditLine;
        var cPaid = 12000m;

        var usedOfA = aPaid - creditFromA;
        Assert.Equal(3548m, balance);
        Assert.Equal(aPaid + cPaid - usedOfA, balance + cPaid);
    }

    [Theory]
    [InlineData(2000, 10000, -2000, 0)]
    [InlineData(10000, 10000, 0, 10000)]
    [InlineData(12000, 10000, 0, 12000)]
    public void ACredit_SmallerThanTheInvoice_IsALine_OtherwiseABalance(decimal credit, decimal total, decimal line, decimal balance)
    {
        Assert.Equal(new CreditUse(line, balance), BillingPricing.UseCredit(credit, total));
    }

    [Theory]
    [InlineData(Currency.PKR, 600.5, 601)]
    [InlineData(Currency.PKR, 600.4, 600)]
    [InlineData(Currency.PKR, -600.5, -601)]
    [InlineData(Currency.USD, 1.005, 1.01)]
    [InlineData(Currency.AED, 2.345, 2.35)]
    [InlineData(Currency.JPY, 1234.5, 1235)]
    [InlineData(Currency.KWD, 1.2345, 1.235)]
    [InlineData(Currency.EUR, 9.995, 10.00)]
    public void Rounding_IsHalfAwayFromZero_ToTheCurrencysDecimals(Currency currency, decimal amount, decimal expected)
    {
        Assert.Equal(expected, CurrencyRules.Round(amount, currency));
    }

    [Fact]
    public void EverySelectableCurrency_HasItsDecimalPlaces_FromIso_ExceptPkrInWholeRupees()
    {
        foreach (var info in CurrencyCatalog.All.Where(info => info.IsSelectable))
            Assert.InRange(CurrencyRules.Decimals(info.Currency), 0, 3);

        Assert.Equal(0, CurrencyRules.Decimals(Currency.PKR));
        Assert.Equal(0, CurrencyRules.Decimals(Currency.JPY));
        Assert.Equal(2, CurrencyRules.Decimals(Currency.EUR));
        Assert.Equal(3, CurrencyRules.Decimals(Currency.BHD));
    }

    [Fact]
    public void Currencies_AreStoredByTheirIsoNumber()
    {
        Assert.Equal(0, (int)Currency.NA);
        Assert.Equal(840, (int)Currency.USD);
        Assert.Equal(784, (int)Currency.AED);
        Assert.Equal(586, (int)Currency.PKR);
    }

    [Fact]
    public void EveryCurrency_IsInTheCatalog_AndOnlyCurrentOnesCanBeChosen()
    {
        foreach (var currency in Enum.GetValues<Currency>())
            Assert.Equal(currency, CurrencyCatalog.Get(currency).Currency);

        Assert.True(CurrencyCatalog.IsSelectable(Currency.EUR));
        Assert.False(CurrencyCatalog.IsSelectable(Currency.NA));
        Assert.False(CurrencyCatalog.IsSelectable(Currency.XAU));
        Assert.False(CurrencyCatalog.IsSelectable(Currency.HRK));
        Assert.Equal("Rs", CurrencyCatalog.GetSymbol(Currency.PKR));
        Assert.Equal("pk", CurrencyCatalog.GetFlag(Currency.PKR));
        Assert.Throws<ArgumentOutOfRangeException>(() => CurrencyRules.Decimals(Currency.XAU));
    }

    [Fact]
    public void RoundedLines_AddUpToTheTotal()
    {
        var lines = new[]
        {
            BillingPricing.LineAmount(1, 5000m, Currency.PKR),
            BillingPricing.Prorate(1500m, 11, 31, Currency.PKR),
            BillingPricing.Prorate(900m, 7, 31, Currency.PKR)
        };

        Assert.All(lines, line => Assert.Equal(decimal.Truncate(line), line));
        Assert.Equal(5000m + 532m + 203m, lines.Sum());
    }
}

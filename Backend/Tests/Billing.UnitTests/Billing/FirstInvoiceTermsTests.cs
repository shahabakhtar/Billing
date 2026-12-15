using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class FirstInvoiceTermsTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);

    [Fact]
    public void WithATrial_StartsTrialing_AndIsDueWhenTheTrialEnds()
    {
        var terms = FirstInvoiceTerms.For(Today, BillingInterval.Monthly, 14, 13_500);

        Assert.Equal(SubscriptionStatus.Trialing, terms.SubscriptionStatus);
        Assert.Equal(InvoiceStatus.Open, terms.InvoiceStatus);
        Assert.Equal(new DateOnly(2026, 12, 27), terms.TrialEndsOn);
        Assert.Equal(new DateOnly(2026, 12, 27), terms.DueOn);
        Assert.Equal(new DateOnly(2026, 12, 27), terms.PeriodStart);
        Assert.Equal(new DateOnly(2027, 1, 27), terms.PeriodEnd);
        Assert.Equal(new DateOnly(2026, 12, 27), terms.PayableUntil);
    }

    [Fact]
    public void WithoutATrial_IsPending_AndDueSevenDaysAfterIssue()
    {
        var terms = FirstInvoiceTerms.For(Today, BillingInterval.Monthly, 0, 9_500);

        Assert.Equal(SubscriptionStatus.Pending, terms.SubscriptionStatus);
        Assert.Equal(InvoiceStatus.Open, terms.InvoiceStatus);
        Assert.Null(terms.TrialEndsOn);
        Assert.Equal(new DateOnly(2026, 12, 20), terms.DueOn);
        Assert.Equal(Today, terms.PeriodStart);
        Assert.Equal(new DateOnly(2027, 1, 13), terms.PeriodEnd);
        Assert.Equal(new DateOnly(2026, 12, 20), terms.PayableUntil);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public void NothingToPay_IsPaidAtOnce_AndActiveWithNoTrial(int trialDays)
    {
        var terms = FirstInvoiceTerms.For(Today, BillingInterval.Yearly, trialDays, 0);

        Assert.Equal(SubscriptionStatus.Active, terms.SubscriptionStatus);
        Assert.Equal(InvoiceStatus.Paid, terms.InvoiceStatus);
        Assert.Null(terms.TrialEndsOn);
        Assert.Equal(Today, terms.PeriodStart);
        Assert.Equal(new DateOnly(2027, 12, 13), terms.PeriodEnd);
    }
}

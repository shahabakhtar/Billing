using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class UnpaidInvoiceStageTests
{
    private static readonly DateOnly Due = new(2026, 12, 29);

    [Theory]
    [InlineData("2026-12-29", InvoiceStatus.Open)]
    [InlineData("2026-12-30", InvoiceStatus.Overdue)]
    // Payable until 28 January, then three days to record a payment made by then.
    [InlineData("2027-01-31", InvoiceStatus.Overdue)]
    [InlineData("2027-02-01", InvoiceStatus.Expired)]
    public void AnOpenInvoice_MovesOnAsItsDatesPass(string today, InvoiceStatus expected)
        => Assert.Equal(expected, UnpaidInvoiceStage.On(InvoiceStatus.Open, Due, DateOnly.Parse(today)));

    [Theory]
    [InlineData(InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Cancelled)]
    [InlineData(InvoiceStatus.Expired)]
    public void ASettledInvoice_NeverChanges(InvoiceStatus status)
        => Assert.Equal(status, UnpaidInvoiceStage.On(status, Due, Due.AddYears(1)));

    [Fact]
    public void PayableUntil_IsThirtyDaysAfterTheDueDate()
        => Assert.Equal(new DateOnly(2027, 1, 28), BillingPeriod.PayableUntil(Due));
}

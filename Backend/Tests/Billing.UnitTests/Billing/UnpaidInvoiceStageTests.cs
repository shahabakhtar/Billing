using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class UnpaidInvoiceStageTests
{
    private static readonly DateOnly Due = new(2026, 12, 29);

    [Theory]
    [InlineData("2026-12-20", InvoiceStatus.Open)]
    [InlineData("2026-12-29", InvoiceStatus.Open)]
    [InlineData("2026-12-30", InvoiceStatus.Expired)]
    [InlineData("2027-02-01", InvoiceStatus.Expired)]
    public void AnOpenInvoice_ExpiresTheDayAfterItsDueDate(string today, InvoiceStatus expected)
        => Assert.Equal(expected, UnpaidInvoiceStage.On(InvoiceStatus.Open, Due, DateOnly.Parse(today)));

    [Fact]
    public void AnOverdueInvoiceFromBefore_ExpiresOnceItsDueDateHasPassed()
        => Assert.Equal(InvoiceStatus.Expired, UnpaidInvoiceStage.On(InvoiceStatus.Overdue, Due, Due.AddDays(1)));

    [Theory]
    [InlineData(InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Cancelled)]
    [InlineData(InvoiceStatus.Expired)]
    public void ASettledInvoice_NeverChanges(InvoiceStatus status)
        => Assert.Equal(status, UnpaidInvoiceStage.On(status, Due, Due.AddYears(1)));

    [Fact]
    public void PayableUntil_IsTheDueDate()
        => Assert.Equal(Due, BillingPeriod.PayableUntil(Due));
}

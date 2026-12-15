using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class BillingInvoiceExtensionsTests
{
    private static BillingInvoice Invoice(InvoiceKind kind) => new()
    {
        Kind = kind,
        IntervalSnapshot = BillingInterval.Monthly,
        PeriodStart = new DateOnly(2027, 1, 14),
        PeriodEnd = new DateOnly(2027, 2, 14),
        DueOn = new DateOnly(2027, 1, 21)
    };

    [Fact]
    public void Renewal_paid_on_the_due_date_keeps_its_dates()
    {
        var (start, end) = Invoice(InvoiceKind.Renewal).PeriodWhenPaidOn(new DateOnly(2027, 1, 21));

        Assert.Equal(new DateOnly(2027, 1, 14), start);
        Assert.Equal(new DateOnly(2027, 2, 14), end);
    }

    [Fact]
    public void Renewal_paid_after_the_due_date_starts_on_the_payment_date()
    {
        var (start, end) = Invoice(InvoiceKind.Renewal).PeriodWhenPaidOn(new DateOnly(2027, 1, 22));

        Assert.Equal(new DateOnly(2027, 1, 22), start);
        Assert.Equal(new DateOnly(2027, 2, 22), end);
    }

    [Fact]
    public void First_invoice_starts_on_the_payment_date_even_when_paid_early()
    {
        var (start, end) = Invoice(InvoiceKind.First).PeriodWhenPaidOn(new DateOnly(2027, 1, 15));

        Assert.Equal(new DateOnly(2027, 1, 15), start);
        Assert.Equal(new DateOnly(2027, 2, 15), end);
    }
}

using System.Globalization;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Invoices;

/// <summary>The words printed on an invoice, shared by the PDF and the invoice view so the two always read the same.</summary>
public static class InvoiceWording
{
    public const string PayWith = "Cash or bank transfer";

    public static string StatusLabel(InvoiceStatus status) => status switch
    {
        InvoiceStatus.PartiallyPaid => "PARTIALLY PAID",
        _ => status.ToString().ToUpperInvariant()
    };

    public static string KindLabel(InvoiceKind kind) => kind switch
    {
        InvoiceKind.First => "First invoice",
        InvoiceKind.PlanChange => "Plan change",
        _ => kind.ToString()
    };

    public static string HowToPay(BillingInvoice invoice) => invoice.Status == InvoiceStatus.Paid
        ? "Nothing is owed on this invoice."
        : $"Pay by bank transfer or in cash. {ContactText(invoice)} Quote {invoice.Number} as the reference.";

    public static string ContactText(BillingInvoice invoice) => string.IsNullOrWhiteSpace(invoice.SellerEmail)
        ? "Contact us to arrange it."
        : $"Contact us at {invoice.SellerEmail} to arrange it.";

    public static string LinePeriod(BillingInvoiceLine line, BillingInvoice invoice)
    {
        var range = $"{Date(line.PeriodStart!.Value)} – {Date(BillingPeriod.LastDay(line.PeriodEnd!.Value))}";
        // An unpaid first invoice's period moves to the payment date (paying ends the trial that day).
        return invoice.Kind == InvoiceKind.First && invoice.Status != InvoiceStatus.Paid
            ? $"{range}, or one {(invoice.IntervalSnapshot == BillingInterval.Yearly ? "year" : "month")} from the day it is paid"
            : range;
    }

    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}

namespace Billing.Core.Domain.Billing;

/// <summary>One counter for all invoices, restarting each year: INV-2027-000001.</summary>
public static class InvoiceNumber
{
    public static string Format(int year, int number) => $"INV-{year}-{number:D6}";
}

using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

public static class CurrencyRules
{
    // ISO decimal places from CurrencyCatalog, except PKR: invoiced in whole rupees (decided 2026-12-09).
    public static int Decimals(Currency currency) => currency == Currency.PKR
        ? 0
        : CurrencyCatalog.Get(currency).Decimals ?? throw new ArgumentOutOfRangeException(nameof(currency), currency, "Not a currency that can be billed in.");

    public static decimal Round(decimal amount, Currency currency) =>
        Math.Round(amount, Decimals(currency), MidpointRounding.AwayFromZero);

    /// <summary>"PKR 13,500", "USD 45.00": the ISO code and the amount with the currency's decimal places.</summary>
    public static string Format(decimal amount, Currency currency) =>
        $"{currency} {Round(amount, currency).ToString("N" + Decimals(currency), System.Globalization.CultureInfo.InvariantCulture)}";
}

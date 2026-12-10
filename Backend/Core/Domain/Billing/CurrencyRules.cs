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
}

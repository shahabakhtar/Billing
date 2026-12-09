using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

public static class CurrencyRules
{
    public static int Decimals(Currency currency) => currency switch
    {
        Currency.USD => 2,
        Currency.AED => 2,
        Currency.PKR => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(currency), currency, null)
    };

    public static decimal Round(decimal amount, Currency currency) =>
        Math.Round(amount, Decimals(currency), MidpointRounding.AwayFromZero);
}

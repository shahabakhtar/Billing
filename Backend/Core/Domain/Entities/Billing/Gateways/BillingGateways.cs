namespace Billing.Core.Domain.Entities.Billing;

public static class BillingGateways
{
    public const string Cash = "cash";
    public const string Polar = "polar";
    public const string Stripe = "stripe";

    public static BillingGateway[] GatewaySet() =>
    [
        new BillingGateway
        {
            Code = Cash,
            Name = "Cash",
            SupportsSeats = false,
            IsMerchantOfRecord = false,
            SupportsSubscriptions = false,
            IsCash = true,
            IsActive = true,
        },
        new BillingGateway
        {
            Code = Polar,
            Name = "Polar",
            SupportsSeats = true,
            IsMerchantOfRecord = true,
            SupportsSubscriptions = true,
            IsActive = true,
        },
        new BillingGateway
        {
            Code = Stripe,
            Name = "Stripe",
            SupportsSeats = true,
            IsMerchantOfRecord = false,
            SupportsSubscriptions = true,
            IsActive = true,
        },
    ];
}

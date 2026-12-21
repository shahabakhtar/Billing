namespace Billing.Application.Config;

/// <summary>Requests allowed per minute from one IP address. Bound from the "RateLimiting" section.</summary>
public sealed class RateLimitConfig
{
    public int SignInPerMinute { get; set; } = 20;
    public int PublicPaymentPerMinute { get; set; } = 30;
}

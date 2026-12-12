namespace Billing.Core.Domain.Entities.Billing;

/// <summary>
/// Our own plan: private, yearly, free. Every application and feature is in it, switched on, and every quota feature
/// is unlimited. It has a 0 Cash price in every region and no other price.
/// </summary>
public static class UnrestrictedPlan
{
    public const string Code = "UNRESTRICTED";
    public const string Name = "Unrestricted";
    public const string Description = "Internal plan: every application and feature on, no limits, free.";
    public const BillingInterval Interval = BillingInterval.Yearly;
}

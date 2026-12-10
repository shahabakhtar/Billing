namespace Billing.Application.Helpers;

/// <summary>A plan code is the one the admin typed, in capitals, or else one made from the name: "Business Plus" becomes BUSINESS-PLUS.</summary>
public static class PlanCode
{
    public const int MaxLength = 40;

    /// <summary>The typed code in capitals. Blank means the code should be made from the name.</summary>
    public static string? FromRequest(string? code)
        => string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();

    public static string FromName(string name) => NameCode.FromName(name, MaxLength, "PLAN");

    public static string FirstFree(string baseCode, IReadOnlyCollection<string> taken) => NameCode.FirstFree(baseCode, taken);
}

namespace Billing.Application.Helpers;

/// <summary>Region codes are made from the region's name: "Rest of world" becomes REST-OF-WORLD.</summary>
public static class RegionCode
{
    public const int MaxLength = 20;

    public static string FromName(string name) => NameCode.FromName(name, MaxLength, "REGION");

    public static string FirstFree(string baseCode, IReadOnlyCollection<string> taken) => NameCode.FirstFree(baseCode, taken);
}

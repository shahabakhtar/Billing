using System.Text;

namespace Billing.Application.Helpers;

/// <summary>Codes made from a name: "Rest of world" becomes REST-OF-WORLD.</summary>
public static class NameCode
{
    // Room kept for a "-999" suffix when the code is already taken.
    private const int SuffixRoom = 4;

    public static string FromName(string name, int maxLength, string fallback)
    {
        var code = new StringBuilder();
        foreach (var character in name.Trim().ToUpperInvariant())
        {
            if (character is >= 'A' and <= 'Z' or >= '0' and <= '9')
                code.Append(character);
            else if (code.Length > 0 && code[^1] != '-')
                code.Append('-');
        }

        var result = code.ToString();
        if (result.Length > maxLength - SuffixRoom)
            result = result[..(maxLength - SuffixRoom)];
        result = result.Trim('-');
        return result.Length == 0 ? fallback : result;
    }

    /// <summary>The base code, or the base with the lowest free suffix (-2, -3, …) when it is taken.</summary>
    public static string FirstFree(string baseCode, IReadOnlyCollection<string> taken)
    {
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        if (!used.Contains(baseCode))
            return baseCode;

        for (var suffix = 2; ; suffix++)
        {
            var candidate = $"{baseCode}-{suffix}";
            if (!used.Contains(candidate))
                return candidate;
        }
    }
}

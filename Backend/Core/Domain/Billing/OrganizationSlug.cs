using System.Text.RegularExpressions;

namespace Billing.Core.Domain.Billing;

/// <summary>An organization's slug is made once from its name ("Acme Corp" → "acme-corp", "acme-corp-2" when taken) and never changes.</summary>
public static partial class OrganizationSlug
{
    public const int MaxBaseLength = 40;
    public const string Fallback = "organization";

    public static string FromName(string name)
    {
        var slug = NonSlugCharacters().Replace(name.Trim().ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > MaxBaseLength)
            slug = slug[..MaxBaseLength].TrimEnd('-');
        return slug.Length == 0 ? Fallback : slug;
    }

    /// <summary>The slug itself when free, else the lowest free "-2", "-3", ….</summary>
    public static string FirstFree(string slug, IReadOnlyCollection<string> used)
    {
        var taken = new HashSet<string>(used, StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(slug))
            return slug;
        var suffix = 2;
        while (taken.Contains($"{slug}-{suffix}"))
            suffix++;
        return $"{slug}-{suffix}";
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugCharacters();
}

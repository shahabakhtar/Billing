namespace Billing.Core.Domain.Entities;

// Chosen to read well behind white initials in both light and dark themes; red is left out (reserved for errors).
public static class AvatarColors
{
    public static readonly IReadOnlyList<string> All =
    [
        "#2563EB",
        "#4F46E5",
        "#7C3AED",
        "#DB2777",
        "#EA580C",
        "#0D9488",
        "#16A34A",
        "#475569"
    ];

    public static bool IsAllowed(string? color)
        => color != null && All.Contains(color, StringComparer.OrdinalIgnoreCase);

    public static string For(Guid id) => All[(int)(BitConverter.ToUInt32(id.ToByteArray(), 0) % (uint)All.Count)];
}

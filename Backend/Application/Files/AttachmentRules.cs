using Billing.Application.Exceptions;

namespace Billing.Application.Files;

/// <summary>What may be attached: PDF, JPG or PNG up to 5 MB, and the content must be what the name says.</summary>
public static class AttachmentRules
{
    public const int MaxSizeBytes = 5 * 1024 * 1024;
    public const string TypeMessage = "Attach a PDF, JPG or PNG file.";
    public const string SizeMessage = "The file must be 5 MB or smaller.";
    public const string EmptyMessage = "The file is empty.";

    private static readonly Dictionary<string, (string ContentType, byte[] Signature)> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ("application/pdf", "%PDF-"u8.ToArray()),
        [".png"] = ("image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        [".jpg"] = ("image/jpeg", [0xFF, 0xD8, 0xFF]),
        [".jpeg"] = ("image/jpeg", [0xFF, 0xD8, 0xFF])
    };

    /// <returns>The content type to store.</returns>
    /// <param name="errorKey">The form field the error belongs to.</param>
    public static string Check(string fileName, ReadOnlySpan<byte> content, string errorKey)
    {
        if (content.Length == 0)
            throw Refuse(errorKey, EmptyMessage);
        if (content.Length > MaxSizeBytes)
            throw Refuse(errorKey, SizeMessage);
        if (!Types.TryGetValue(Path.GetExtension(fileName), out var type) || !content.StartsWith(type.Signature))
            throw Refuse(errorKey, TypeMessage);
        return type.ContentType;
    }

    private static ModelValidationException Refuse(string errorKey, string message) => new([(errorKey, message)]);
}

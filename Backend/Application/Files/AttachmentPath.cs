namespace Billing.Application.Files;

public static class AttachmentPath
{
    private const int MaxNameLength = 80;

    public static string For(Guid organizationId, string folder, Guid entityId, Guid fileId, string fileName)
        => $"{organizationId:D}/{folder}/{entityId:D}/{fileId:N}_{SafeName(fileName)}";

    /// <summary>The uploaded name without folders or characters that a file system or a URL treats specially.</summary>
    public static string SafeName(string fileName)
    {
        var name = fileName.Replace('\\', '/').Split('/')[^1];
        var extension = Path.GetExtension(name).ToLowerInvariant();
        var stem = new string(Path.GetFileNameWithoutExtension(name)
            .Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-')
            .Take(MaxNameLength)
            .ToArray()).Trim('-');
        return $"{(stem.Length == 0 ? "file" : stem)}{extension}";
    }
}

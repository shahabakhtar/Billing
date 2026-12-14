using Billing.Core.Domain.Entities.Files;

namespace Billing.Application.Config;

/// <summary>Where attachments are kept. Bound from the "FileStorage" section.</summary>
public class FileStorageConfig
{
    /// <summary>Where new files are written: LocalStorage or S3.</summary>
    public StorageType Type { get; set; } = StorageType.LocalStorage;
    public LocalStorageConfig LocalStorage { get; set; } = new();
    public S3StorageConfig S3 { get; set; } = new();

    public bool IsValid => Type != StorageType.S3
        || (!string.IsNullOrWhiteSpace(S3.BucketName) && !string.IsNullOrWhiteSpace(S3.Region));
}

public class LocalStorageConfig
{
    /// <summary>The folder files are written to. Empty means wwwroot/UploadedFiles under the API's folder.</summary>
    public string UploadPath { get; set; } = string.Empty;
}

/// <summary>Credentials are not settings: the AWS SDK takes them from the server's role, profile or environment.</summary>
public class S3StorageConfig
{
    public string BucketName { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
}

using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Files;

public enum StorageType
{
    LocalStorage = 0,
    S3 = 1
}

/// <summary>One stored attachment. The bytes live in file storage; the entity it belongs to keeps this row's id.</summary>
public class AppFile : IEntity, ILogCreated
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }

    /// <summary>Relative to the storage root: {organizationId}/{folder}/{entityId}/{fileId}_{name}.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The file name as it was uploaded, used when it is downloaded.</summary>
    public string Title { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    /// <summary>Which storage holds the file, so old files stay readable after the storage for new ones changes.</summary>
    public StorageType StorageType { get; set; }

    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
}

using Billing.Core.Domain.Entities.Files;

namespace Billing.Application.Abstractions;

/// <summary>One place attachment bytes can be kept. Paths are relative to its root and use forward slashes.</summary>
public interface IFileStorageService
{
    StorageType Type { get; }

    Task SaveAsync(string path, Stream content, CancellationToken cancellationToken = default);

    /// <returns>Null when there is no file at the path.</returns>
    Task<Stream?> OpenReadAsync(string path, CancellationToken cancellationToken = default);

    Task DeleteAsync(string path, CancellationToken cancellationToken = default);
}

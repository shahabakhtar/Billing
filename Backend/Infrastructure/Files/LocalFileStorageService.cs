using Billing.Application.Abstractions;
using Billing.Application.Config;
using Billing.Core.Domain.Entities.Files;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Files;

/// <summary>Attachments on the server's disk. The API does not serve this folder, so files leave it only through an endpoint.</summary>
public sealed class LocalFileStorageService : IFileStorageService
{
    private readonly string _root;

    public LocalFileStorageService(IOptions<FileStorageConfig> options, IHostEnvironment environment)
    {
        var configured = options.Value.LocalStorage.UploadPath.Trim();
        _root = Path.GetFullPath(configured.Length > 0
            ? configured
            : Path.Combine(environment.ContentRootPath, "wwwroot", "UploadedFiles"));
    }

    public StorageType Type => StorageType.LocalStorage;

    public async Task SaveAsync(string path, Stream content, CancellationToken cancellationToken = default)
    {
        var fullPath = Resolve(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        // CreateNew: a stored file is never overwritten.
        await using var target = new FileStream(fullPath, FileMode.CreateNew);
        await content.CopyToAsync(target, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(string path, CancellationToken cancellationToken = default)
    {
        var fullPath = Resolve(path);
        return Task.FromResult<Stream?>(File.Exists(fullPath) ? File.OpenRead(fullPath) : null);
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default)
    {
        var fullPath = Resolve(path);
        if (File.Exists(fullPath))
            File.Delete(fullPath);
        return Task.CompletedTask;
    }

    private string Resolve(string path)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_root, path));
        if (!fullPath.StartsWith(Path.TrimEndingDirectorySeparator(_root) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("The file path leads outside the storage folder.");
        return fullPath;
    }
}

using Billing.Application.Abstractions;
using Billing.Application.Exceptions;
using Billing.Application.Files;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities.Files;

namespace Billing.Application.Services;

public sealed record FileUpload(string FileName, Stream Content);

public sealed record FileDownload(string FileName, string ContentType, Stream Content);

/// <summary>
/// The only way attachments are saved and read. It does not decide who may see a file: the service that owns the
/// entity checks that and passes the entity's organization.
/// </summary>
public sealed class FileService
{
    private const int MaxTitleLength = 255;

    private readonly IAppFileRepository _files;
    private readonly FileStorageFactory _storages;

    public FileService(IAppFileRepository files, FileStorageFactory storages)
    {
        _files = files;
        _storages = storages;
    }

    /// <summary>
    /// Checks the upload, writes it and adds its row. Inside a caller's transaction, call <see cref="DiscardAsync"/>
    /// if that transaction fails: rolling back removes the row but not the file.
    /// </summary>
    public async Task<AppFile> SaveForEntityAsync(
        FileUpload upload, string folder, Guid organizationId, Guid entityId,
        string errorKey = "attachment", CancellationToken cancellationToken = default)
    {
        using var content = await ReadAsync(upload.Content, cancellationToken);
        var contentType = AttachmentRules.Check(upload.FileName, content.GetBuffer().AsSpan(0, (int)content.Length), errorKey);

        var storage = _storages.ForNewFiles;
        var id = Guid.NewGuid();
        var title = upload.FileName.Replace('\\', '/').Split('/')[^1];
        var file = new AppFile
        {
            Id = id,
            OrganizationId = organizationId,
            Path = AttachmentPath.For(organizationId, folder, entityId, id, upload.FileName),
            Title = title.Length > MaxTitleLength ? title[^MaxTitleLength..] : title,
            ContentType = contentType,
            SizeBytes = content.Length,
            StorageType = storage.Type
        };

        content.Position = 0;
        await storage.SaveAsync(file.Path, content, cancellationToken);
        try
        {
            return await _files.Add(file);
        }
        catch
        {
            await storage.DeleteAsync(file.Path, CancellationToken.None);
            throw;
        }
    }

    public async Task<FileDownload> OpenAsync(Guid fileId, Guid organizationId, CancellationToken cancellationToken = default)
    {
        var file = await _files.GetBySpec(new AppFileSpecification { Id = fileId, OrganizationId = organizationId, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("File not found.");
        var content = await _storages.Get(file.StorageType).OpenReadAsync(file.Path, cancellationToken)
            ?? throw new NotFoundException("File not found.");
        return new FileDownload(file.Title, file.ContentType, content);
    }

    public Task DiscardAsync(AppFile file) => _storages.Get(file.StorageType).DeleteAsync(file.Path);

    // Stops one byte past the limit, so an oversized upload is refused without being read whole.
    private static async Task<MemoryStream> ReadAsync(Stream source, CancellationToken cancellationToken)
    {
        var content = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while (content.Length <= AttachmentRules.MaxSizeBytes && (read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            content.Write(buffer, 0, read);
        return content;
    }
}

using Billing.Application.Abstractions;
using Billing.Application.Config;
using Billing.Core.Domain.Entities.Files;
using Microsoft.Extensions.Options;

namespace Billing.Application.Files;

/// <summary>New files go to the configured storage; an existing file is read from the one recorded on its row.</summary>
public sealed class FileStorageFactory
{
    private readonly IEnumerable<IFileStorageService> _storages;
    private readonly FileStorageConfig _config;

    public FileStorageFactory(IEnumerable<IFileStorageService> storages, IOptions<FileStorageConfig> config)
    {
        _storages = storages;
        _config = config.Value;
    }

    public IFileStorageService ForNewFiles => Get(_config.Type);

    public IFileStorageService Get(StorageType type) => _storages.Single(storage => storage.Type == type);
}

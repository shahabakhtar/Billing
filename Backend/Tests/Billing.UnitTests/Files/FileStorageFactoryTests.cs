using Billing.Application.Config;
using Billing.Application.Files;
using Billing.Core.Domain.Entities.Files;
using Billing.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace Billing.UnitTests.Files;

public class FileStorageFactoryTests
{
    [Theory]
    [InlineData(StorageType.LocalStorage)]
    [InlineData(StorageType.S3)]
    public void NewFiles_GoToTheConfiguredStorage_AndOldFilesKeepTheirs(StorageType configured)
    {
        var options = Options.Create(new FileStorageConfig { Type = configured, LocalStorage = { UploadPath = Path.GetTempPath() } });
        var factory = new FileStorageFactory([new LocalFileStorageService(options, null!), new S3FileStorageService(options)], options);

        Assert.Equal(configured, factory.ForNewFiles.Type);
        Assert.Equal(StorageType.LocalStorage, factory.Get(StorageType.LocalStorage).Type);
        Assert.Equal(StorageType.S3, factory.Get(StorageType.S3).Type);
    }

    [Fact]
    public void S3_NeedsABucketAndARegion()
    {
        Assert.False(new FileStorageConfig { Type = StorageType.S3 }.IsValid);
        Assert.True(new FileStorageConfig { Type = StorageType.S3, S3 = { BucketName = "receipts", Region = "eu-west-1" } }.IsValid);
        Assert.True(new FileStorageConfig().IsValid);
    }
}

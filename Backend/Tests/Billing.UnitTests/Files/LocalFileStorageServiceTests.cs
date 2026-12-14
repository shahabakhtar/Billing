using Billing.Application.Config;
using Billing.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace Billing.UnitTests.Files;

public sealed class LocalFileStorageServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"billing-files-{Guid.NewGuid():N}");
    private readonly LocalFileStorageService _storage;

    public LocalFileStorageServiceTests()
    {
        _storage = new LocalFileStorageService(Options.Create(new FileStorageConfig { LocalStorage = { UploadPath = _root } }), null!);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task AFile_IsSaved_Read_AndDeleted()
    {
        await _storage.SaveAsync("tenant/Payments/1/a.pdf", new MemoryStream([1, 2, 3]));

        await using (var content = await _storage.OpenReadAsync("tenant/Payments/1/a.pdf"))
        {
            var copy = new MemoryStream();
            await content!.CopyToAsync(copy);
            Assert.Equal([1, 2, 3], copy.ToArray());
        }

        await _storage.DeleteAsync("tenant/Payments/1/a.pdf");
        Assert.Null(await _storage.OpenReadAsync("tenant/Payments/1/a.pdf"));
    }

    [Fact]
    public async Task AStoredFile_IsNeverOverwritten()
    {
        await _storage.SaveAsync("a.pdf", new MemoryStream([1]));

        await Assert.ThrowsAsync<IOException>(() => _storage.SaveAsync("a.pdf", new MemoryStream([2])));
    }

    [Fact]
    public async Task APathOutsideTheStorageFolder_IsRefused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.SaveAsync("../outside.pdf", new MemoryStream([1])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.OpenReadAsync("../outside.pdf"));
    }
}

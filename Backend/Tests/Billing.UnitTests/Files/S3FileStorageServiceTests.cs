using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Billing.Infrastructure.Files;

namespace Billing.UnitTests.Files;

public class S3FileStorageServiceTests
{
    private readonly FakeS3 _s3 = new();
    private readonly S3FileStorageService _storage;

    public S3FileStorageServiceTests()
    {
        _storage = new S3FileStorageService(_s3, "receipts");
    }

    [Fact]
    public async Task AFile_IsSaved_Read_AndDeleted_UnderItsPath()
    {
        await _storage.SaveAsync("org/Payments/1/a.pdf", new MemoryStream([1, 2, 3]));
        Assert.Equal("receipts/org/Payments/1/a.pdf", Assert.Single(_s3.Objects.Keys));

        var copy = new MemoryStream();
        await (await _storage.OpenReadAsync("org/Payments/1/a.pdf"))!.CopyToAsync(copy);
        Assert.Equal([1, 2, 3], copy.ToArray());

        await _storage.DeleteAsync("org/Payments/1/a.pdf");
        Assert.Null(await _storage.OpenReadAsync("org/Payments/1/a.pdf"));
    }

    [Fact]
    public async Task RefusedAccess_IsAnError_NotAMissingFile()
    {
        _s3.ReadError = "AccessDenied";

        await Assert.ThrowsAsync<AmazonS3Exception>(() => _storage.OpenReadAsync("a.pdf"));
    }

    // Keeps objects in memory; the client's calls are virtual, so nothing reaches AWS.
    private sealed class FakeS3 : AmazonS3Client
    {
        public FakeS3() : base(new BasicAWSCredentials("test", "test"), RegionEndpoint.USEast1)
        {
        }

        public Dictionary<string, byte[]> Objects { get; } = [];
        public string? ReadError { get; set; }

        public override Task<PutObjectResponse> PutObjectAsync(PutObjectRequest request, CancellationToken cancellationToken = default)
        {
            var copy = new MemoryStream();
            request.InputStream.CopyTo(copy);
            Objects[$"{request.BucketName}/{request.Key}"] = copy.ToArray();
            return Task.FromResult(new PutObjectResponse());
        }

        public override Task<GetObjectResponse> GetObjectAsync(string bucketName, string key, CancellationToken cancellationToken = default)
        {
            var found = Objects.TryGetValue($"{bucketName}/{key}", out var content);
            if (ReadError != null || !found)
                throw new AmazonS3Exception("Refused") { ErrorCode = ReadError ?? "NoSuchKey", StatusCode = HttpStatusCode.NotFound };
            return Task.FromResult(new GetObjectResponse { ResponseStream = new MemoryStream(content!) });
        }

        public override Task<DeleteObjectResponse> DeleteObjectAsync(string bucketName, string key, CancellationToken cancellationToken = default)
        {
            Objects.Remove($"{bucketName}/{key}");
            return Task.FromResult(new DeleteObjectResponse());
        }
    }
}

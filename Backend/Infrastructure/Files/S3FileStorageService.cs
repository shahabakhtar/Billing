using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Billing.Application.Abstractions;
using Billing.Application.Config;
using Billing.Core.Domain.Entities.Files;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Files;

/// <summary>Attachments in a private S3 bucket, keyed by their path. Files leave it only through an endpoint.</summary>
public sealed class S3FileStorageService : IFileStorageService, IDisposable
{
    private readonly Lazy<IAmazonS3> _client;
    private readonly string _bucket;

    public S3FileStorageService(IOptions<FileStorageConfig> options)
    {
        var settings = options.Value.S3;
        _bucket = settings.BucketName.Trim();
        // Created on first use, so a server on local storage needs no AWS settings.
        _client = new Lazy<IAmazonS3>(() => new AmazonS3Client(RegionEndpoint.GetBySystemName(settings.Region.Trim())));
    }

    public S3FileStorageService(IAmazonS3 client, string bucket)
    {
        _bucket = bucket;
        _client = new Lazy<IAmazonS3>(client);
    }

    public StorageType Type => StorageType.S3;

    public async Task SaveAsync(string path, Stream content, CancellationToken cancellationToken = default)
    {
        await _client.Value.PutObjectAsync(
            new PutObjectRequest { BucketName = _bucket, Key = path, InputStream = content, AutoCloseStream = false },
            cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _client.Value.GetObjectAsync(_bucket, path, cancellationToken);
            return response.ResponseStream;
        }
        // Only a missing object: a missing bucket or refused access must surface as an error.
        catch (AmazonS3Exception exception) when (exception.ErrorCode == "NoSuchKey")
        {
            return null;
        }
    }

    public async Task DeleteAsync(string path, CancellationToken cancellationToken = default)
    {
        await _client.Value.DeleteObjectAsync(_bucket, path, cancellationToken);
    }

    public void Dispose()
    {
        if (_client.IsValueCreated)
            _client.Value.Dispose();
    }
}

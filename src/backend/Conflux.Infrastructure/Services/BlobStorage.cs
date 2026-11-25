using Amazon.S3;
using Amazon.S3.Model;
using Conflux.Application.Options;
using Conflux.Application.Services;
using Conflux.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Collections.ObjectModel;
using System.Net;

namespace Conflux.Infrastructure.Services;

internal sealed class BlobStorage(
    IAmazonS3 s3Client,
    [FromKeyedServices("PreSignS3")] IAmazonS3 preSignS3Client,
    ILogger<BlobStorage> logger,
    IOptions<S3Options> options,
    TimeProvider timeProvider
) : IBlobStorage {
    private readonly S3Options _options = options.Value;
    private readonly string _keyPrefix = NormalizePrefix(options.Value.KeyPrefix);

    public async Task<Result> Upload(string key, Stream stream, string contentType, CancellationToken cancellationToken = default) {
        var uploadRequest = new PutObjectRequest {
            InputStream = stream,
            BucketName = _options.BucketName,
            Key = PrefixKey(key),
            ContentType = contentType,
            UseChunkEncoding = false,
        };

        try {
            PutObjectResponse response = await s3Client.PutObjectAsync(uploadRequest, cancellationToken);

            switch (response.HttpStatusCode) {
                case HttpStatusCode.OK or HttpStatusCode.Created:
                    return Result.Success();

                case HttpStatusCode.Unauthorized:
                    return Errors.InvalidCredentials("S3");

                case HttpStatusCode.ServiceUnavailable:
                    return Errors.ConnectionFailure("S3");

                case HttpStatusCode.MethodNotAllowed:
                    return Errors.Discontinued("S3 no longer support Email Grantee ACLs.");

                default:
                    logger.LogWarning("Unhandled S3 response status code {c}.", response.HttpStatusCode);
                    return Errors.UnexpectedError();
            }
        } catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.ConnectionError) {
            return Errors.ConnectionFailure("S3");
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while uploading file to S3.");
            return Errors.UnexpectedError();
        }
    }
    
    public async Task<Result> Delete(string key, CancellationToken cancellationToken = default) {
        try {
            var response = await s3Client.DeleteObjectAsync(_options.BucketName, PrefixKey(key), cancellationToken);
            GC.KeepAlive(response);
            
            return Result.Success();
        } catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.ConnectionError) {
            return Errors.ConnectionFailure("S3");
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while deleting file from S3.");
            return Errors.UnexpectedError();
        }
    }

    public async Task<Result> DeleteRange(IEnumerable<string> keys, CancellationToken cancellationToken = default) {
        foreach (var batch in keys.Chunk(1000)) {
            var deleteRequest = new DeleteObjectsRequest {
                BucketName = _options.BucketName,
                Objects = [..batch.Select(k => new KeyVersion { Key = PrefixKey(k) })],
            };

            try {
                var response = await s3Client.DeleteObjectsAsync(deleteRequest, cancellationToken);

                if (response.DeleteErrors is { Count: > 0 }) {
                    bool anyCriticalError = response.DeleteErrors
                        .Any(e => e.Code != "NoSuchKey" && e.Code != "NotFound");

                    if (anyCriticalError) {
                        return Errors.StorageError("Failed to delete some objects due to server errors.");
                    }
                }
            } catch (DeleteObjectsException ex) {
                bool anyCriticalError = ex.Response.DeleteErrors
                    .Any(e => e.Code != "NoSuchKey" && e.Code != "NotFound");

                if (anyCriticalError) {
                    return Errors.StorageError("Failed to delete some objects due to server errors.", ex.Message);
                }
            } catch (AmazonS3Exception ex) when (ex.ErrorCode is "NoSuchKey" or "NotFound" || ex.StatusCode == HttpStatusCode.NotFound) {
                // swallow if the whole request failed because the files didn't exist
            } catch (OperationCanceledException) {
                throw;
            } catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.ConnectionError) {
                return Errors.ConnectionFailure("S3");
            } catch (Exception e) {
                logger.LogError(e, "Exception thrown while deleting file from S3.");
                return Errors.UnexpectedError();
            }
        }

        return Result.Success();
    }

    public async Task<Result> Copy(string from, string to, CancellationToken cancellationToken = default) {
        try {
            var response = await s3Client.CopyObjectAsync(
                _options.BucketName, 
                PrefixKey(from), 
                _options.BucketName, 
                PrefixKey(to), 
                cancellationToken
            );
            GC.KeepAlive(response);
            
            return Result.Success();
        } catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.ErrorCode == "NoSuchKey") {
            return Errors.FileNotExists(from);
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while copying file in S3.");
            return Errors.UnexpectedError();
        }
    }

    public async Task<Stream?> GetStream(string key, CancellationToken cancellationToken = default) {
        try {
            return await s3Client.GetObjectStreamAsync(_options.BucketName, PrefixKey(key), ReadOnlyDictionary<string, object>.Empty, cancellationToken);
        } catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound) {
            return null;
        }
    }

    public async Task<bool> Exists(string key, CancellationToken cancellationToken = default) {
        try {
            await s3Client.GetObjectMetadataAsync(_options.BucketName, PrefixKey(key), cancellationToken);
            return true;
        } catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound) {
            return false;
        }
    }

    public string GeneratePreSignedUrl(string key, TimeSpan expireIn) {
        var request = new GetPreSignedUrlRequest {
            BucketName = _options.BucketName,
            Key = PrefixKey(key),
            Expires = timeProvider.GetUtcNow().Add(expireIn).UtcDateTime,
            Verb = HttpVerb.GET,
            Protocol = _options.PreSignEndpoint.StartsWith("https") ? Protocol.HTTPS : Protocol.HTTP,
        };

        return preSignS3Client.GetPreSignedURL(request);
    }

    public string GenerateDownloadPreSignedUrl(string key, string? fileName, TimeSpan expireIn) {
        var request = new GetPreSignedUrlRequest {
            BucketName = _options.BucketName,
            Key = PrefixKey(key),
            Expires = timeProvider.GetUtcNow().Add(expireIn).UtcDateTime,
            Verb = HttpVerb.GET,
            Protocol = _options.PreSignEndpoint.StartsWith("https") ? Protocol.HTTPS : Protocol.HTTP,
            ResponseHeaderOverrides = new() {
                ContentDisposition = string.IsNullOrWhiteSpace(fileName) ? "attachment" : $"attachment; filename=\"{fileName}\"",
            },
        };

        return preSignS3Client.GetPreSignedURL(request);
    }
    
    private string PrefixKey(string key) {
        if (string.IsNullOrEmpty(_keyPrefix)) {
            return key;
        }

        var normalizedKey = key.TrimStart('/');
        return normalizedKey.StartsWith(_keyPrefix, StringComparison.Ordinal)
            ? normalizedKey
            : $"{_keyPrefix}{normalizedKey}";
    }
    
    private static string NormalizePrefix(string? prefix) {
        var trimmed = prefix?.Trim('/') ?? string.Empty;
        return string.IsNullOrEmpty(trimmed) ? string.Empty : $"{trimmed}/";
    }
}
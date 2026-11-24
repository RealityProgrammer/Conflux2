using Amazon.S3;
using Amazon.S3.Model;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TUnit.Core.Interfaces;

namespace Conflux.IntegrationTests.Infrastructure;

public sealed partial class GarageFixture : IAsyncInitializer, IAsyncDisposable {
    private const int S3Port = 3900;
    private const int RpcPort = 3901;
    private const int AdminPort = 3903;
    
    private IContainer? _container;
    
    public string ServiceUrl => $"http://{_container!.Hostname}:{_container.GetMappedPublicPort(S3Port)}";
    public string BucketName { get; } = "conflux-integration-tests-media";
    
    public string AccessKey { get; private set; } = string.Empty;
    public string SecretKey { get; private set; } = string.Empty;
    public string Region => "garage";
    
    public async Task InitializeAsync() {
        var rpcSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var adminToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var metricsToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        
        var configContent = $"""
                             metadata_dir = "/var/lib/garage/meta"
                             data_dir = "/var/lib/garage/data"
                             db_engine = "sqlite"

                             replication_factor = 1

                             rpc_bind_addr = "[::]:{RpcPort}"
                             rpc_public_addr = "127.0.0.1:{RpcPort}"
                             rpc_secret = "{rpcSecret}"

                             [s3_api]
                             s3_region = "{Region}"
                             api_bind_addr = "[::]:{S3Port}"
                             root_domain = ".s3.garage.localhost"

                             [admin]
                             api_bind_addr = "[::]:{AdminPort}"
                             admin_token = "{adminToken}"
                             metrics_token = "{metricsToken}"
                             """;

        byte[] configContentBytes = Encoding.UTF8.GetBytes(configContent);
        
        _container = new ContainerBuilder("dxflrs/garage:458ccfa5e22bce7f06f346db0373f2ca18345c28")
            .WithResourceMapping(configContentBytes, FilePath.Of("/etc/garage.toml"))
            .WithCommand("server")
            .WithPortBinding(S3Port, assignRandomHostPort: true)
            .WithPortBinding(AdminPort, assignRandomHostPort: true)
            .WithTmpfsMount("/var/lib/garage/meta")
            .WithTmpfsMount("/var/lib/garage/data")
            .WithEnvironment("GARAGE_METADATA_DIR", "/var/lib/garage/meta")
            .WithEnvironment("GARAGE_DATA_DIR", "/var/lib/garage/data")
            .WithEnvironment("GARAGE_S3_API_REGION", Region)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(req => req
                    .ForPort(S3Port)
                    .ForPath("/")
                    .ForStatusCodeMatching(status => (int)status is >= 200 and < 500)))
            .Build();

        try {
            await _container.StartAsync();
            await SetupContainerEnvironment();
        } catch (Exception ex) {
            var logs = await _container.GetLogsAsync();
            throw new InvalidOperationException($"Garage container failed to initialize.\nStdout:\n{logs.Stdout}\nStderr:\n{logs.Stderr}", ex);
        }
    }

    private async Task SetupContainerEnvironment() {
        var container = _container ?? throw new InvalidOperationException("Garage container not started.");
        
        // get node id
        var statusResult = await container.ExecAsync(["/garage", "status"]);
        EnsureSuccess(statusResult, "garage status");
        
        var nodeId = ExtractNodeId(statusResult.Stdout);
        
        // setup single-node layout and assign layout version 1
        var assignResult = await container.ExecAsync([
            "/garage", "layout", "assign", "-z", "dc1", "-c", "1G", nodeId,
        ]);
        EnsureSuccess(assignResult, "garage layout assign");
        
        var applyResult = await container.ExecAsync([
            "/garage", "layout", "apply", "--version", "1",
        ]);
        EnsureSuccess(applyResult, "garage layout apply");
        
        // create bucket
        var bucketResult = await container.ExecAsync([
            "/garage", "bucket", "create", BucketName,
        ]);
        EnsureSuccess(bucketResult, "garage bucket create");
        
        // create api key and parse to extract
        const string keyName = "integration-test-key";
        var keyResult = await container.ExecAsync([
            "/garage", "key", "create", keyName,
        ]);
        EnsureSuccess(keyResult, "garage key create");
        
        (AccessKey, SecretKey) = ParseKeyCredentials(keyResult.Stdout);
        
        // grant read, write, and owner permissions on the test bucket
        var allowResult = await container.ExecAsync([
            "/garage", "bucket", "allow", "--read", "--write", "--owner", BucketName, "--key", keyName,
        ]);
        EnsureSuccess(allowResult, "garage bucket allow");
    }
    
    private static void EnsureSuccess(ExecResult result, string commandName) {
        if (result.ExitCode != 0) {
            throw new InvalidOperationException($"Command \"{commandName}\" failed with exit code {result.ExitCode}.\nStdout: {result.Stdout}\nStderr: {result.Stderr}");
        }
    }
    
    private static string ExtractNodeId(string stdout) {
        var match = NodeIdRegex.Match(stdout);

        return match.Success ?
            match.Value :
            throw new InvalidOperationException($"Could not parse Garage node ID from status output:\n{stdout}");
    }
    
    private static (string KeyId, string SecretKey) ParseKeyCredentials(string stdout) {
        var keyMatch = KeyIdRegex.Match(stdout);
        var secretMatch = SecretKeyRegex.Match(stdout);

        if (!keyMatch.Success || !secretMatch.Success) {
            throw new InvalidOperationException($"Could not parse Garage key credentials from output:\n{stdout}");
        }

        return (keyMatch.Groups[1].Value, secretMatch.Groups[1].Value);
    }
    
    public async Task DeleteByPrefixAsync(string keyPrefix, CancellationToken cancellationToken = default) {
        var normalizedPrefix = keyPrefix.Trim('/');
        if (string.IsNullOrWhiteSpace(normalizedPrefix)) {
            throw new ArgumentException("Key prefix cannot be empty when cleaning up test objects.", nameof(keyPrefix));
        }

        using var s3Client = new AmazonS3Client(AccessKey, SecretKey, new AmazonS3Config {
            ServiceURL = ServiceUrl,
            ForcePathStyle = true,
            AuthenticationRegion = Region,
        });
        
        var prefixWithSlash = $"{normalizedPrefix}/";
        string? continuationToken = null;

        do {
            var listResponse = await s3Client.ListObjectsV2Async(new() {
                BucketName = BucketName,
                Prefix = prefixWithSlash,
                ContinuationToken = continuationToken,
            }, cancellationToken);

            if (listResponse.S3Objects is { Count: > 0 }) {
                foreach (var batch in listResponse.S3Objects.Chunk(1000)) {
                    await s3Client.DeleteObjectsAsync(new() {
                        BucketName = BucketName,
                        Objects = [.. batch.Select(obj => new KeyVersion { Key = obj.Key })],
                    }, cancellationToken);
                }
            }

            continuationToken = listResponse.IsTruncated == true ? listResponse.NextContinuationToken : null;
        } while (continuationToken is not null);
    }
    
    public async ValueTask DisposeAsync() {
        if (_container is not null) {
            await _container.DisposeAsync();
        }
    }
    
    [GeneratedRegex(@"\b[0-9a-f]{16,}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex NodeIdRegex { get; }
    
    [GeneratedRegex(@"Key ID:\s*(GK[0-9a-fA-F]+)", RegexOptions.Compiled)]
    private static partial Regex KeyIdRegex { get; }

    [GeneratedRegex(@"Secret key:\s*([0-9a-fA-F]{64})", RegexOptions.Compiled)]
    private static partial Regex SecretKeyRegex { get; }
}
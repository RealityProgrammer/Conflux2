using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;
using TUnit.AspNetCore;

namespace Conflux.IntegrationTests.Infrastructure;

public abstract class IntegrationTestsBase : WebApplicationTest<WebApplicationFactory, Program> {
    protected string BlobKeyPrefix { get; private set; } = string.Empty;

    protected override void ConfigureTestConfiguration(IConfigurationBuilder config) {
        base.ConfigureTestConfiguration(config);

        BlobKeyPrefix = GetIsolatedName("blob");

        config.AddInMemoryCollection(new Dictionary<string, string?> {
            ["S3:KeyPrefix"] = BlobKeyPrefix,
        });
    }
    
    protected async Task CreateUser(HttpClient client, string email, string password) {
        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    protected async Task LoginUser(HttpClient client, string email, string password) {
        var response = await client.PostAsJsonAsync("api/auth/login", new {
            email,
            password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected async Task CreateAndAuthenticateUser(HttpClient client, string email, string password) {
        await CreateUser(client, email, password);
        await LoginUser(client, email, password);
    }
    
    [After(Test)]
    public async Task CleanupBlobStoragePrefixAsync() {
        if (!string.IsNullOrWhiteSpace(BlobKeyPrefix)) {
            await GlobalFactory.Garage.DeleteByPrefixAsync(BlobKeyPrefix);
        }
    }
}

using Conflux.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
    
    protected static async Task CreateUser(HttpClient client, string email, string password) {
        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    protected static async Task<Guid> LoginUser(HttpClient client, string email, string password) {
        var response = await client.PostAsJsonAsync("api/auth/login", new {
            email,
            password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var deserializedResponse = await response.Content.ReadFromJsonAsync<ApiResponse<AuthenticateController.LoginResponse>>();
        deserializedResponse.Should().NotBeNull();
        deserializedResponse.Data.Should().NotBeNull();
        
        return deserializedResponse.Data.Authorization.Id;
    }

    protected static async Task<Guid> CreateAndAuthenticateUser(HttpClient client, string email, string password) {
        await CreateUser(client, email, password);
        return await LoginUser(client, email, password);
    }

    protected async Task<ApplicationDbContext> CreateVerificationDbContext() {
        var dbContextFactory = Factory.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        return await dbContextFactory.CreateDbContextAsync();
    }
    
    [After(HookType.Test)]
    public async Task CleanupBlobStoragePrefixAsync() {
        if (!string.IsNullOrWhiteSpace(BlobKeyPrefix)) {
            await GlobalFactory.Garage.DeleteByPrefixAsync(BlobKeyPrefix);
        }
    }
}

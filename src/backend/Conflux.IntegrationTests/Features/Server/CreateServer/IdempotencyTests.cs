using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conflux.IntegrationTests.Features.Server.CreateServer;

public sealed class IdempotencyTests : IntegrationTestsBase {
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);

        services.AddTransient<IStartupFilter, TestResponseDropStartupFilter>();
    }
    
    [Test]
    public async Task CreateServer_MissingIdempotencyKey_ReturnsExpectedResponse() {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/communities");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("TestServer"), nameof(ServerController.CreateServerRequest.Name));

        request.Content = content;
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoIdempotencyKeyHeader));
    }

    [Test]
    public async Task CreateServer_Idempotency_OnlyCreatesOnce() {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1);
        await SetAntiforgeryToken(client);
        
        string idempotencyKey = Guid.NewGuid().ToString();
        string serverName = GetIsolatedName("server");

        await new Func<Task>(async () => {
            using MultipartFormDataContent content = new();
            content.Add(new StringContent(serverName), nameof(ServerController.CreateServerRequest.Name));
        
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/communities");
            request.Content = content;
            request.Headers.Add(ResponseDropSimulatingMiddleware.HeaderName, "1");
            SetIdempotencyKey(request, idempotencyKey);
            
            await client.SendAsync(request);
        }).Should().ThrowAsync<HttpRequestException>();
        
        // resend
        {
            using MultipartFormDataContent content = new();
            content.Add(new StringContent(serverName), nameof(ServerController.CreateServerRequest.Name));

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/communities");
            request.Content = content;
            SetIdempotencyKey(request, idempotencyKey);
            
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }

        await using var dbContext = await CreateDbContext();

        var serverCount = await dbContext.CommunityServers
            .Where(m => m.Name == serverName)
            .CountAsync();

        serverCount.Should().Be(1);
    }
}
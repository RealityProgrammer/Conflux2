using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conflux.IntegrationTests.Features.Server.CreateRole;

public sealed class IdempotencyTests : IntegrationTestsBase {
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);

        services.AddTransient<IStartupFilter, TestResponseDropStartupFilter>();
    }
    
    [Test]
    public async Task CreateRole_MissingIdempotencyKey_ReturnsExpectedResponse() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role01"), options: DefaultSerializerOptions);
        
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoIdempotencyKeyHeader));
    }

    [Test]
    public async Task CreateRole_Idempotency_OnlyCreatesOnce() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);

        string idempotencyKey = Guid.NewGuid().ToString();

        await new Func<Task>(async () => {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
            request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role01"), options: DefaultSerializerOptions);
            request.Headers.Add(ResponseDropSimulatingMiddleware.HeaderName, "1");
            SetIdempotencyKey(request, idempotencyKey);

            await clients[0].SendAsync(request);
        }).Should().ThrowAsync<HttpRequestException>();
        
        // resend
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
            request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role01"), options: DefaultSerializerOptions);
            SetIdempotencyKey(request, idempotencyKey);
            
            using var response = await clients[0].SendAsync(request);
            response.EnsureSuccessStatusCode();
        }
        
        await using var dbContext = await CreateDbContext();
        
        var roleCount = await dbContext.CommunityServerRoles
            .Where(m => m.CommunityServerId == serverDto.Id && m.Name == "Role01")
            .CountAsync();

        roleCount.Should().Be(1);
    }
}
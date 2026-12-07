using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi.Controllers.Server;

namespace Conflux.IntegrationTests.Features.Server.CreateRole;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task CreateRole_Successful_ExecutesExpectedWorkflow() {
        (var clients, var serverDto) = await QuickSetupServerScenario(2, 0, "TestServer");
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role01"));
        SetIdempotencyKey(request);
            
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
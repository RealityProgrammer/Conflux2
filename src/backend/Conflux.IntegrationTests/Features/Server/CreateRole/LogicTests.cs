using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conflux.IntegrationTests.Features.Server.CreateRole;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task CreateRole_NoServer_Returns400() {
        var clients = await QuickSetupUserClients(0);
        await SetAntiforgeryToken(clients[0]);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{Guid.Empty}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role01"), options: DefaultSerializerOptions);
        SetIdempotencyKey(request);
        
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Server");
    }
    
    [Test]
    public async Task CreateRole_Successful_ExecutesExpectedWorkflow() {
        var clients = await QuickSetupUserClients(0, 1, 2);
        var serverDto = await CreateServer(clients[0]);
        
        TaskCompletionSource<ServerRoleCreatedEvent> creatorTcs = new(Task.CompletedTask);
        await using var ownerHub = await CreateHubConnection(clients[0]);
        ownerHub.On<ServerRoleCreatedEvent>(nameof(IConfluxClient.ServerRoleCreated), @event => {
            creatorTcs.TrySetResult(@event);
        });
        
        TaskCompletionSource<ServerRoleCreatedEvent> plebEventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var plebHub = await CreateHubConnection(clients[2]);
        plebHub.On<ServerRoleCreatedEvent>(nameof(IConfluxClient.ServerRoleCreated), @event => {
            plebEventTcs.TrySetResult(@event);
        });
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role01"), options: DefaultSerializerOptions);
        SetIdempotencyKey(request);
            
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        Func<Task> task1 = () => plebEventTcs.Task;
        await task1.Should().NotCompleteWithinAsync(3.Seconds(), "CreateRole should not publish ServerRoleCreated to creator");
        
        Func<Task> task2 = () => plebEventTcs.Task;
        await task2.Should().NotCompleteWithinAsync(3.Seconds(), "CreateRole should not publish ServerRoleCreated to members without ManageRoles permission");
    }
}
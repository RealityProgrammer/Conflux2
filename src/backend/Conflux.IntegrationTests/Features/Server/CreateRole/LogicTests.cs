using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server.CreateRole;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task CreateRole_NoServer_Returns404() {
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
    [Arguments(PermissionState.Disable, PermissionState.Disable)]
    [Arguments(PermissionState.Enable, PermissionState.Disable)]
    [Arguments(PermissionState.Disable, PermissionState.Enable)]
    public async Task CreateRole_InsufficientPermissions_Returns403(PermissionState manageRole, PermissionState createRole) {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Role01");
        await UpdateServerRole(clients[0], serverDto.Id, role.Id, new(
            Optional<string>.Undefined,
            Optional<int>.Undefined, 
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.ManageRoles] = manageRole,
                [ServerPermission.CreateRole] = createRole,
            }
        ));
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role02"), options: DefaultSerializerOptions);
        SetIdempotencyKey(request);
            
        using var response = await clients[1].SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerRoleDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("permission");
    }
    
    [Test]
    public async Task CreateRole_SufficientPermissions_Returns201() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Role01");
        await UpdateServerRole(clients[0], serverDto.Id, role.Id, new(
            Optional<string>.Undefined,
            Optional<int>.Undefined, 
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.ManageRoles] = PermissionState.Enable,
                [ServerPermission.CreateRole] = PermissionState.Enable,
            }
        ));

        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role.Id]);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role02"), options: DefaultSerializerOptions);
        SetIdempotencyKey(request);
            
        using var response = await clients[1].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
    
    [Test]
    public async Task CreateRole_Successful_ExecutesExpectedWorkflow() {
        // owner, member without ManageRoles permission, setup listener connection
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        await using var ownerHub = BuildHubConnection(clients[0]);
        
        TaskCompletionSource<ServerRoleCreatedEvent> creatorTcs = new(Task.CompletedTask);
        ownerHub.On<ServerRoleCreatedEvent>(nameof(IConfluxClient.ServerRoleCreated), @event => {
            creatorTcs.TrySetResult(@event);
        });

        await StartHubConnection(ownerHub, clients[0]);
        
        await using var plebHub = BuildHubConnection(clients[1]);
        
        TaskCompletionSource<ServerRoleCreatedEvent> plebEventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        plebHub.On<ServerRoleCreatedEvent>(nameof(IConfluxClient.ServerRoleCreated), @event => {
            plebEventTcs.TrySetResult(@event);
        });

        await StartHubConnection(plebHub, clients[1]);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest("Role01"), options: DefaultSerializerOptions);
        SetIdempotencyKey(request);
            
        using var response = await clients[0].SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerRoleDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        var roleResponse = apiResponse.Data;
        roleResponse.Name.Should().Be("Role01");
        roleResponse.AuthorizeLevel.Should().Be(1);

        Func<Task> task1 = () => creatorTcs.Task;
        await task1.Should().NotCompleteWithinAsync(3.Seconds(), "CreateRole should not publish ServerRoleCreated to creator");
        
        Func<Task> task2 = () => plebEventTcs.Task;
        await task2.Should().NotCompleteWithinAsync(3.Seconds(), "CreateRole should not publish ServerRoleCreated to members without ManageRoles permission");

        await using var dbContext = await CreateDbContext();
        var roleEntity = await dbContext.CommunityServerRoles
            .Where(r => r.Id == roleResponse.Id)
            .SingleAsync();

        roleEntity.AuthorizeLevel.Should().Be(1);
        roleEntity.Name.Should().Be("Role01");
        roleEntity.SpecialRoleType.Should().Be(SpecialRoleType.None);
    }
}
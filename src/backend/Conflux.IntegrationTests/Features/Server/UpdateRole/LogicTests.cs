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

namespace Conflux.IntegrationTests.Features.Server.UpdateRole;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task UpdateRole_UpdateCreatedRoleSuccessful_ExecutesExpectedWorkflow() {
        // setup owner and event listener, server and role
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var user1Hub = await CreateHubConnection(clients[1]);

        TaskCompletionSource<ServerRoleUpdatedEvent> updateEventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user1Hub.On<ServerRoleUpdatedEvent>(nameof(IConfluxClient.ServerRoleUpdated), @event => {
            updateEventTcs.TrySetResult(@event);
        });
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Role");
        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role.Id]);
        
        // act
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{role.Id}", 
            new RoleController.UpdateRoleRequest(
                "Role01",
                20,
                new Dictionary<ServerPermission, PermissionState> {
                    [ServerPermission.SendMessage] = PermissionState.Enable,
                }
            ),
            DefaultSerializerOptions
        );
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // api response
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerRoleDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        {
            var returnData = apiResponse.Data;
            
            returnData.Id.Should().Be(role.Id);
            returnData.Name.Should().Be("Role01");
            returnData.AuthorizeLevel.Should().Be(20);
            
            var kvp = returnData.Permissions.Should().ContainSingle().Which;
            kvp.Key.Should().Be(ServerPermission.SendMessage);
            kvp.Value.Should().Be(PermissionState.Enable);
        }

        // event listening
        Func<Task> task = () => updateEventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "UpdateServerRole should publish ServerRoleUpdated");
        
        // database value
        await using var dbContext = await CreateDbContext();

        var roleEntity = await dbContext.CommunityServerRoles
            .Where(r => r.Id == role.Id)
            .Include(r => r.Permissions)
            .SingleAsync();
        
        roleEntity.Id.Should().Be(role.Id);
        roleEntity.Name.Should().Be("Role01");
        roleEntity.AuthorizeLevel.Should().Be(20);
        roleEntity.Permissions.Should().Contain(p => p.Permission == ServerPermission.SendMessage)
            .Which.State.Should().Be(PermissionState.Enable);
        
        // the user 1 get authorize info, should reflect updated values
        var authorizeData = await GetServerMemberAuthorizeInfo(clients[1], serverDto.Id);

        authorizeData.AuthorizeLevel.Should().Be(20);
        authorizeData.Roles.Should().Contain(p => p.Id == role.Id);
        authorizeData.EffectivePermissions.Should().Contain(ServerPermission.SendMessage);
    }
    
    [Test]
    public async Task UpdateRole_UpdateDefaultRoleSuccessful_ExecutesExpectedWorkflow() {
        // setup owner and event listener, server and role
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var user1Hub = await CreateHubConnection(clients[1]);

        TaskCompletionSource<ServerDefaultRoleUpdatedEvent> updateEventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user1Hub.On<ServerDefaultRoleUpdatedEvent>(nameof(IConfluxClient.ServerDefaultRoleUpdated), @event => {
            updateEventTcs.TrySetResult(@event);
        });
        
        // act
        await using var dbContext = await CreateDbContext();
        
        // get default role id
        Guid roleId = await dbContext.CommunityServerRoles
            .Where(r => r.CommunityServerId == serverDto.Id && r.SpecialRoleType == SpecialRoleType.Default)
            .Select(r => r.Id)
            .SingleAsync();
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{roleId}", 
            new RoleController.UpdateRoleRequest(
                Optional<string>.Undefined,
                Optional<int>.Undefined, 
                new Dictionary<ServerPermission, PermissionState> {
                    [ServerPermission.SendMessage] = PermissionState.Enable,
                }
            ),
            DefaultSerializerOptions
        );
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // api response
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerRoleDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        {
            var returnData = apiResponse.Data;
            
            returnData.Id.Should().Be(roleId);
            returnData.Name.Should().Be("Default");
            returnData.AuthorizeLevel.Should().Be(-1);
            
            returnData.Permissions.Should().ContainKey(ServerPermission.SendMessage)
                .WhoseValue.Should().Be(PermissionState.Enable);
        }

        // event listening
        Func<Task> task = () => updateEventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "UpdateServerRole should publish ServerRoleUpdated");
        
        // database value
        var roleEntity = await dbContext.CommunityServerRoles
            .Where(r => r.Id == roleId)
            .Include(r => r.Permissions)
            .SingleAsync();
        
        roleEntity.Id.Should().Be(roleId);
        roleEntity.Name.Should().Be("Default");
        roleEntity.AuthorizeLevel.Should().Be(-1);
        roleEntity.Permissions.Should().Contain(p => p.Permission == ServerPermission.SendMessage)
            .Which.State.Should().Be(PermissionState.Enable);
        
        // the user 1 get authorize info, should reflect updated values
        var authorizeData = await GetServerMemberAuthorizeInfo(clients[1], serverDto.Id);

        authorizeData.AuthorizeLevel.Should().Be(-1);
        authorizeData.EffectivePermissions.Should().Contain(ServerPermission.SendMessage);
    }
}
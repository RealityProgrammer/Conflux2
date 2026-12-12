// ReSharper disable PossibleMultipleEnumeration

using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class DeleteRoleTests : IntegrationTestsBase {
    [Test]
    public async Task DeleteRole_NonExistingRole_Returns400() {
        // setup owner, member, role, event listener
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);

        // act
        using var response = await clients[0].DeleteAsync($"api/communities/{serverDto.Id}/roles/{Guid.Empty}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Rr]ole");
    }
    
    [Test]
    public async Task DeleteRole_RoleWithHigherAuthorizeLevel_Returns403() {
        // setup owner, updater, roles and configurations.
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role1");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role2");

        await UpdateServerRole(clients[0], serverDto.Id, role1.Id, new(
            Optional<string>.Undefined, 
            50,
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.ManageRoles] = PermissionState.Enable,
                [ServerPermission.DeleteRole] = PermissionState.Enable,
            }
        ));
        
        await UpdateServerRole(clients[0], serverDto.Id, role2.Id, new(
            Optional<string>.Undefined, 
            100,
            null
        ));

        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role1.Id]);
        
        // act
        using var response = await clients[1].DeleteAsync( $"api/communities/{serverDto.Id}/roles/{role2.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().MatchRegex("[Aa]uthorize [Ll]evel");
    }
    
    [Test]
    [Arguments(PermissionState.Disable, PermissionState.Disable)]
    [Arguments(PermissionState.Enable, PermissionState.Disable)]
    [Arguments(PermissionState.Disable, PermissionState.Enable)]
    public async Task DeleteRole_InsufficientPermissions_Returns403(PermissionState manageRole, PermissionState deleteRole) {
        // setup owner, updater, roles and configurations.
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role1");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role2");

        await UpdateServerRole(clients[0], serverDto.Id, role1.Id, new(
            Optional<string>.Undefined, 
            100,
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.ManageRoles] = manageRole,
                [ServerPermission.DeleteRole] = deleteRole,
            }
        ));
        
        await UpdateServerRole(clients[0], serverDto.Id, role2.Id, new(
            Optional<string>.Undefined, 
            50,
            null
        ));

        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role1.Id]);
        
        // act
        using var response = await clients[1].DeleteAsync( $"api/communities/{serverDto.Id}/roles/{role2.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("permission");
    }
    
    [Test]
    public async Task DeleteRole_SufficientPermissions_Returns403() {
        // setup owner, updater, roles and configurations.
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role1");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role2");

        await UpdateServerRole(clients[0], serverDto.Id, role1.Id, new(
            Optional<string>.Undefined, 
            100,
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.ManageRoles] = PermissionState.Enable,
                [ServerPermission.DeleteRole] = PermissionState.Enable,
            }
        ));
        
        await UpdateServerRole(clients[0], serverDto.Id, role2.Id, new(
            Optional<string>.Undefined, 
            50,
            null
        ));

        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role1.Id]);
        
        // act
        using var response = await clients[1].DeleteAsync( $"api/communities/{serverDto.Id}/roles/{role2.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
    
    [Test]
    public async Task DeleteRole_Successfully_ExecutesExpectedWorkflow() {
        // setup owner, member, role, event listener
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var role = await CreateServerRole(clients[0], serverDto.Id, "Role");
        role = await UpdateServerRole(clients[0], serverDto.Id, role.Id, new(
            Optional<string>.Undefined,
            Optional<int>.Undefined,
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.SendMessage] = PermissionState.Enable,
            }
        ));
        
        await using var plebHub = BuildHubConnection(clients[1]);

        TaskCompletionSource<ServerRoleDeletedEvent> deleteEventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        plebHub.On<ServerRoleDeletedEvent>(nameof(IConfluxClient.ServerRoleDeleted), @event => {
            deleteEventTcs.TrySetResult(@event);
        });
        
        await StartHubConnection(plebHub, clients[1]);
        
        // act
        using var response = await clients[0].DeleteAsync($"api/communities/{serverDto.Id}/roles/{role.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Func<Task> task = () => deleteEventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "DeleteServerRole should publish ServerRoleDeleted");

        var authorizeInfo = await GetServerMemberAuthorizeInfo(clients[1], serverDto.Id);
        authorizeInfo.AuthorizeLevel.Should().Be(-1);
        authorizeInfo.Roles.Should().Match(roles => !roles.Any() || roles.Single().SpecialRoleType == SpecialRoleType.Default, "deletion should remove role from authorize info");
        authorizeInfo.EffectivePermissions.Should().NotContain(ServerPermission.SendMessage);
    }
}
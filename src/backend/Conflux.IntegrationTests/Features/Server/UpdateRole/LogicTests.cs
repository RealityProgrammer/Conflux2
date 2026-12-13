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
    public async Task UpdateRole_NonExistingRole_Returns400() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{Guid.Empty}", 
            new RoleController.UpdateRoleRequest(
                Optional<string>.Undefined, 
                Optional<int>.Undefined, 
                null
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Rr]ole");
    }
    
    [Test]
    [Arguments(SpecialRoleType.Default)]
    public async Task UpdateRole_RenameSpecialRole_Returns403(SpecialRoleType type) {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);
        
        await using var dbContext = await CreateDbContext();
        
        // get default role id
        Guid roleId = await dbContext.CommunityServerRoles
            .Where(r => r.CommunityServerId == serverDto.Id && r.SpecialRoleType == type)
            .Select(r => r.Id)
            .SingleAsync();
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{roleId}", 
            new RoleController.UpdateRoleRequest(
                "OverwriteName",
                Optional<int>.Undefined, 
                null
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("name").And.Contain("special");
    }
    
    [Test]
    public async Task UpdateRole_UpdateOwnerRole_Returns403() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);
        
        await using var dbContext = await CreateDbContext();
        
        // get default role id
        Guid roleId = await dbContext.CommunityServerRoles
            .Where(r => r.CommunityServerId == serverDto.Id && r.SpecialRoleType == SpecialRoleType.Owner)
            .Select(r => r.Id)
            .SingleAsync();
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{roleId}", 
            new RoleController.UpdateRoleRequest(
                "OverwriteName",
                1, 
                null
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("Owner");
    }
    
    [Test]
    public async Task UpdateRole_UpdateAuthorizeLevelOfDefaultRole_Returns403() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);
        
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
                1_000, 
                null
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("Default").And.Contain("level");
    }

    [Test]
    [Arguments(PermissionState.Disable, PermissionState.Disable)]
    [Arguments(PermissionState.Enable, PermissionState.Disable)]
    [Arguments(PermissionState.Enable, PermissionState.Enable)]
    public async Task UpdateRole_InsufficientPermissions_Returns403(PermissionState manageRole, PermissionState updateRole) {
        // owner and updater
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Role");
        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role.Id]);
        
        await using var dbContext = await CreateDbContext();
        
        // get default role id
        Guid roleId = await dbContext.CommunityServerRoles
            .Where(r => r.CommunityServerId == serverDto.Id && r.SpecialRoleType == SpecialRoleType.Default)
            .Select(r => r.Id)
            .SingleAsync();
        
        using var response = await clients[1].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{roleId}", 
            new RoleController.UpdateRoleRequest(
                Optional<string>.Undefined,
                Optional<int>.Undefined, 
                new Dictionary<ServerPermission, PermissionState> {
                    [ServerPermission.ManageRoles] = manageRole,
                    [ServerPermission.UpdateRole] = updateRole,
                }
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("permission");
    }
    
    [Test]
    public async Task UpdateRole_SufficientPermission_Returns403() {
        // owner and updater
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role1");
        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role1.Id]);
        
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role2");

        await UpdateServerRole(clients[0], serverDto.Id, role1.Id, new(
            Optional<string>.Undefined,
            50,
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.ManageRoles] = PermissionState.Enable,
                [ServerPermission.UpdateRole] = PermissionState.Enable,
            }
        ));
        
        await UpdateServerRole(clients[0], serverDto.Id, role2.Id, new(
            Optional<string>.Undefined,
            25,
            null
        ));
        
        using var response = await clients[1].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{role2.Id}", 
            new RoleController.UpdateRoleRequest(
                Optional<string>.Undefined,
                Optional<int>.Undefined, 
                new Dictionary<ServerPermission, PermissionState> {
                    [ServerPermission.ManageRoles] = PermissionState.Enable,
                    [ServerPermission.UpdateRole] = PermissionState.Enable,
                }
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
    
    [Test]
    public async Task UpdateRole_UpdateCreatedRoleSuccessful_ExecutesExpectedWorkflow() {
        // setup owner and event listener, server and role
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        await using var user1Hub = BuildHubConnection(clients[1]);

        TaskCompletionSource<ServerRoleUpdatedEvent> updateEventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user1Hub.On<ServerRoleUpdatedEvent>(nameof(IConfluxClient.ServerRoleUpdated), @event => {
            updateEventTcs.TrySetResult(@event);
        });

        await StartHubConnection(user1Hub, clients[1]);
        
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
        
        await using var user1Hub = BuildHubConnection(clients[1]);
        
        TaskCompletionSource<ServerDefaultRoleUpdatedEvent> updateEventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user1Hub.On<ServerDefaultRoleUpdatedEvent>(nameof(IConfluxClient.ServerDefaultRoleUpdated), @event => {
            updateEventTcs.TrySetResult(@event);
        });

        await StartHubConnection(user1Hub, clients[1]);
        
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
        await task.Should().CompleteWithinAsync(3.Seconds(), "UpdateServerRole with default role should publish ServerDefaultRoleUpdated");
        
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
    
    [Test]
    public async Task UpdateRole_RoleWithHigherAuthorizeLevel_Returns403() {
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
                [ServerPermission.UpdateRole] = PermissionState.Enable,
            }
        ));
        
        await UpdateServerRole(clients[0], serverDto.Id, role2.Id, new(
            Optional<string>.Undefined, 
            100,
            null
        ));

        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role1.Id]);
        
        // act
        using var response = await clients[1].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{role2.Id}", 
            new RoleController.UpdateRoleRequest(
                Optional<string>.Undefined,
                25, 
                null
            ),
            DefaultSerializerOptions
        );
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().MatchRegex("[Aa]uthorize [Ll]evel");
    }
    
    [Test]
    public async Task UpdateRole_UpdateHigherAuthorizeLevelValue_Returns403() {
        // simulating the scenario that can cause privilege escalation.
        
        // setup owner, updater, roles and configurations.
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role1");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role2");
        
        // role 1 disable (mostly) everything, role 2 enable everything, so effective permissions of user
        // is nothing beside role update, UpdateRole should prevent user to update role 2 to higher authorize
        // value, which overwrite the disable everything

        var perms = Enum.GetValues<ServerPermission>()
            .ToDictionary(p => p, _ => PermissionState.Disable);
        
        perms[ServerPermission.ManageRoles] = PermissionState.Enable;
        perms[ServerPermission.UpdateRole] = PermissionState.Enable;

        await UpdateServerRole(clients[0], serverDto.Id, role1.Id, new(
            Optional<string>.Undefined, 
            50,
            perms
        ));
        
        await UpdateServerRole(clients[0], serverDto.Id, role2.Id, new(
            Optional<string>.Undefined, 
            40,
            Enum.GetValues<ServerPermission>().ToDictionary(p => p, _ => PermissionState.Enable)
        ));

        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), [role1.Id, role2.Id]);
        
        // act
        using var response = await clients[1].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{role2.Id}", 
            new RoleController.UpdateRoleRequest(
                Optional<string>.Undefined,
                100, 
                null
            ),
            DefaultSerializerOptions
        );
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().MatchRegex("[Aa]uthorize [Ll]evel");

        var authorizeInfo = await GetServerMemberAuthorizeInfo(clients[1], serverDto.Id);
        authorizeInfo.EffectivePermissions.Should().BeEquivalentTo([
            ServerPermission.ManageRoles,
            ServerPermission.UpdateRole,
        ]);
        authorizeInfo.AuthorizeLevel.Should().Be(50);
    }
}
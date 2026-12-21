using Conflux.Application.Features.Server;
using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;

namespace Conflux.IntegrationTests.Features.Server.UpdateMemberRoles;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task UpdateMemberRoles_AddNonExistRoleId_NotReturnsErrorResponse() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role01");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role02");

        var testUser1Id = GetUserId(1);

        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{testUser1Id}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [Guid.NewGuid(), role1.Id, Guid.NewGuid(), role2.Id, Guid.NewGuid()],
                []
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateDbContext();
        var member = await dbContext.CommunityServerMembers
            .Where(m => m.CommunityServerId == serverDto.Id && m.UserId == testUser1Id)
            .Include(m => m.Roles)
            .SingleAsync();

        member.Roles.Should().HaveCount(2);
        member.Roles.Should().Contain(r => r.Id == role1.Id);
        member.Roles.Should().Contain(r => r.Id == role2.Id);
    }
    
    [Test]
    public async Task UpdateMemberRoles_RemoveNonExistRoleId_NotReturnsErrorResponse() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role01");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role02");

        var testUser1Id = GetUserId(1);

        using var response1 = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{testUser1Id}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [Guid.NewGuid(), role1.Id, Guid.NewGuid(), role2.Id, Guid.NewGuid()],
                []
            ),
            DefaultSerializerOptions
        );
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        using var response2 = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{testUser1Id}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [],
                [Guid.NewGuid(), role1.Id, Guid.NewGuid()]
            ),
            DefaultSerializerOptions
        );
        response2.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateDbContext();
        var member = await dbContext.CommunityServerMembers
            .Where(m => m.CommunityServerId == serverDto.Id && m.UserId == testUser1Id)
            .Include(m => m.Roles)
            .SingleAsync();

        member.Roles.Should().ContainSingle().Which.Id.Should().Be(role2.Id);
    }

    [Test]
    public async Task UpdateMemberRoles_UpdateMemberWithHigherAuthorizeLevel_Returns403() {
        // owner, role updater, random dude with higher authorize level
        var clients = await QuickSetupUserClients(0, 1, 2);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: 2);
        await JoinServer(clients[1], invitationId);
        await JoinServer(clients[2], invitationId);
        
        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Lower");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Higher");

        await UpdateServerRole(clients[0], serverDto.Id, role1.Id, new(
            Optional<string>.Undefined, 
            50, 
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.ManageMembers] = PermissionState.Enable,
                [ServerPermission.UpdateMemberRoles] = PermissionState.Enable,
            }
        ));
        
        await UpdateServerRole(clients[0], serverDto.Id, role2.Id, new(
            Optional<string>.Undefined, 
            100, 
            ReadOnlyDictionary<ServerPermission, PermissionState>.Empty
        ));

        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(1), addRoleIds: [role1.Id]);
        await UpdateServerMemberRoles(clients[0], serverDto.Id, GetUserId(2), addRoleIds: [role2.Id]);
        
        // act
        using var response = await clients[1].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{GetUserId(2)}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [],
                [role2.Id]
            ),
            DefaultSerializerOptions
        );
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("authorize level").And.Contain("greater");
    }

    [Test]
    public async Task UpdateMemberRoles_RemoveOwnerRole_Ignore() {
        // owner and updater
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);
        
        await using var dbContext = await CreateDbContext();
        
        // get owner role id
        Guid roleId = await dbContext.CommunityServerRoles
            .Where(r => r.CommunityServerId == serverDto.Id && r.SpecialRoleType == SpecialRoleType.Owner)
            .Select(r => r.Id)
            .SingleAsync();
        
        // act
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{GetUserId(0)}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [],
                [roleId]
            ),
            DefaultSerializerOptions
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var authorizeInfo = await GetServerMemberAuthorizeInfo(clients[0], serverDto.Id);
        authorizeInfo.Roles.Should().Contain(r => r.SpecialRoleType == SpecialRoleType.Owner);
    }
    
    [Test]
    [Arguments(SpecialRoleType.Default), Arguments(SpecialRoleType.Owner)]
    public async Task UpdateMemberRoles_AddSpecialRole_Ignore(SpecialRoleType specialRoleType) {
        // owner and updater
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        await using var dbContext = await CreateDbContext();
        
        // get owner role id
        Guid roleId = await dbContext.CommunityServerRoles
            .Where(r => r.CommunityServerId == serverDto.Id && r.SpecialRoleType == specialRoleType)
            .Select(r => r.Id)
            .SingleAsync();
        
        // act
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{GetUserId(1)}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [roleId],
                []
            ),
            DefaultSerializerOptions
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var authorizeInfo = await GetServerMemberAuthorizeInfo(clients[1], serverDto.Id);
        authorizeInfo.Roles.Should().NotContain(r => r.SpecialRoleType == specialRoleType);
    }

    [Test]
    public async Task UpdateMemberRoles_NonMember_Returns404() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Role01");
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{GetUserId(1)}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [role.Id],
                []
            ),
            DefaultSerializerOptions
        );
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Mm]ember");
    }

    [Test]
    public async Task UpdateMemberRoles_Successful_ExecutesExpectedWorkflow() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var role1 = await CreateServerRole(clients[0], serverDto.Id, "Role01");
        var role2 = await CreateServerRole(clients[0], serverDto.Id, "Role02");

        await using var user1Hub = BuildHubConnection(clients[1]);

        TaskCompletionSource<MemberRolesUpdatedNotification> eventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user1Hub.On<MemberRolesUpdatedNotification>(nameof(IConfluxClient.MemberRolesUpdated), @event => {
            eventTcs.TrySetResult(@event);
        });

        await StartHubConnection(user1Hub, clients[1]);
        
        var testUser1Id = GetUserId(1);

        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/members/{testUser1Id}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(
                [role1.Id, role2.Id],
                []
            ),
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        Func<Task> task = () => eventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "UpdateMemberRoles should publish MemberRolesUpdated to member");
        
        await using var dbContext = await CreateDbContext();
        
        var memberEntity = await dbContext.CommunityServerMembers
            .Where(m => m.CommunityServerId == serverDto.Id && m.UserId == testUser1Id)
            .Include(m => m.Roles)
            .Include(m => m.HighestAuthorizeRole)
            .SingleAsync();
        
        memberEntity.Roles.Should().HaveCount(2);
        memberEntity.Roles.Should().Contain(r => r.Id == role1.Id);
        memberEntity.Roles.Should().Contain(r => r.Id == role2.Id);
        memberEntity.HighestAuthorizeLevel.Should().Be(1);
        memberEntity.HighestAuthorizeRole.Id.ToString().Should().BeOneOf(role1.Id.ToString(), role2.Id.ToString());
    }
}
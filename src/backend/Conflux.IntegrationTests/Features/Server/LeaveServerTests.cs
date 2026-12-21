using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class LeaveServerTests : IntegrationTestsBase {
    [Test]
    public async Task LeaveServer_NoServer_Returns404() {
        var clients = await QuickSetupUserClients(0);
        await SetAntiforgeryToken(clients[0]);

        var response = await clients[0].DeleteAsync($"api/communities/{Guid.Empty}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task LeaveServer_NotJoinedServer_Returns404() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        await SetAntiforgeryToken(clients[1]);
        
        var response = await clients[1].DeleteAsync($"api/communities/{serverDto.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task LeaveServer_Successful_ExecutesExpectedWorkflow() {
        var clients = await QuickSetupUserClients(0, 1, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        
        await SetAntiforgeryToken(clients[1]);
        await JoinServer(clients[1], invitationId);
        
        await using var ownerHub = BuildHubConnection(clients[0]);
        
        TaskCompletionSource<UserLeftServerEvent> userLeftTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ownerHub.On<UserLeftServerEvent>(nameof(IConfluxClient.UserLeftServer), @event => {
            userLeftTcs.TrySetResult(@event);
        });
        
        await StartHubConnection(ownerHub, clients[0]);

        await using var participantHub = BuildHubConnection(clients[1]);

        TaskCompletionSource<LeftServerEvent> leftTcs1 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        participantHub.On<LeftServerEvent>(nameof(IConfluxClient.LeftServer), @event => {
            leftTcs1.TrySetResult(@event);
        });
        
        await StartHubConnection(participantHub, clients[1]);
        
        await using var participantHub2 = BuildHubConnection(clients[2]);

        TaskCompletionSource<LeftServerEvent> leftTcs2 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        participantHub2.On<LeftServerEvent>(nameof(IConfluxClient.LeftServer), @event => {
            leftTcs2.TrySetResult(@event);
        });
        
        await StartHubConnection(participantHub2, clients[2]);
        
        using var response = await clients[1].DeleteAsync($"api/communities/{serverDto.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        
        Func<Task> task1 = () => userLeftTcs.Task;
        await task1.Should().CompleteWithinAsync(3.Seconds(), "LeaveServer should broadcast UserLeftServer to Owner or any members with ManageMembers role");

        Func<Task> task2 = () => leftTcs1.Task;
        await task2.Should().NotCompleteWithinAsync(3.Seconds(), "LeaveServer should not broadcast LeftServer to invoking connection");

        Func<Task> task3 = () => leftTcs2.Task;
        await task3.Should().CompleteWithinAsync(3.Seconds(), "LeaveServer should broadcast LeftServer to other connections of same user");

        var memberUserId = GetUserId(1);
        
        await using var dbContext = await CreateDbContext();

        var memberEntity = await dbContext.CommunityServerMembers
            .Where(m => m.CommunityServerId == serverDto.Id && m.UserId == memberUserId)
            .Include(m => m.Roles)
            .Include(m => m.HighestAuthorizeRole)
            .SingleAsync();
        
        memberEntity.Roles.Should().BeEmpty();
        memberEntity.HighestAuthorizeLevel.Should().Be(-1);
        memberEntity.HighestAuthorizeRole.Should().NotBeNull();
        memberEntity.HighestAuthorizeRole.SpecialRoleType.Should().Be(SpecialRoleType.Default);
        memberEntity.Status.Should().Be(MembershipStatus.Left);
    }
}
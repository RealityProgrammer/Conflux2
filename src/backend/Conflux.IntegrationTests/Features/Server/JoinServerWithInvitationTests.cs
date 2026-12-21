using Conflux.Application.Enums;
using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class JoinServerWithInvitationTests : IntegrationTestsBase {
    [Test]
    public async Task JoinServerWithInvitation_NoInvitation_Returns404() {
        var clients = await QuickSetupUserClients(0);
        
        await SetAntiforgeryToken(clients[0]);
        using var response = await clients[0].PostAsync("api/invitations/__NonExistingInvitation/join", null);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Invitation");
    }
    
    [Test]
    public async Task JoinServerWithInvitation_Successful_ExecutesExpectedWorkflow() {
        const int maxUses = 3;
        
        var clients = await QuickSetupUserClients(0, 1, 1);
        var serverDto = await CreateServer(clients[0]);
        
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: maxUses);

        var ownerHub = BuildHubConnection(clients[0]);
        
        TaskCompletionSource<UserJoinedServerEvent> userJoinedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ownerHub.On<UserJoinedServerEvent>(nameof(IConfluxClient.UserJoinedServer), @event => {
            userJoinedTcs.TrySetResult(@event);
        });
        
        await StartHubConnection(ownerHub, clients[0]);

        await SetAntiforgeryToken(clients[1]);
        var participantHub = BuildHubConnection(clients[1]);

        TaskCompletionSource<JoinedServerEvent> joinedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        participantHub.On<JoinedServerEvent>(nameof(IConfluxClient.JoinedServer), @event => {
            joinedTcs.TrySetResult(@event);
        });
        
        await StartHubConnection(participantHub, clients[1]);
        
        using var response = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        Func<Task> task1 = () => userJoinedTcs.Task;
        await task1.Should().CompleteWithinAsync(3.Seconds(), "JoinServerWithInvitation should broadcast UserJoinedServer to Owner or any members with ManageMembers role");

        Func<Task> task2 = () => joinedTcs.Task;
        await task2.Should().CompleteWithinAsync(3.Seconds(), "JoinServerWithInvitation should broadcast JoinedServer");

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
        memberEntity.Status.Should().Be(MembershipStatus.Active);

        var invitationEntity = await dbContext.Invitations
            .Where(i => i.Id == invitationId)
            .SingleAsync();

        invitationEntity.MaxUses.Should().Be(3);
        invitationEntity.CurrentUses.Should().Be(1);
    }
    
    [Test]
    public async Task JoinServerWithInvitation_AlreadyJoinedServer_Returns409() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: 3);

        await SetAntiforgeryToken(clients[1]);
        
        using var response1 = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        using var response2 = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response2.StatusCode.Should().Be(HttpStatusCode.Conflict);
        
        var apiResponse = await response2.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AlreadyJoinedServer));
        
        await using var dbContext = await CreateDbContext();
        
        var invitationEntity = await dbContext.Invitations
            .Where(i => i.Id == invitationId)
            .SingleAsync();

        invitationEntity.MaxUses.Should().Be(3);
        invitationEntity.CurrentUses.Should().Be(1);
    }

    [Test]
    public async Task JoinServerWithInvitation_OutOfUsage_Returns410() {
        var clients = await QuickSetupUserClients(0, 1, 2);
        var serverDto = await CreateServer(clients[0]);

        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: 1);
        
        await SetAntiforgeryToken(clients[1]);
        
        using var response1 = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        await SetAntiforgeryToken(clients[2]);
        
        using var response2 = await clients[2].PostAsync($"api/invitations/{invitationId}/join", null);
        response2.StatusCode.Should().Be(HttpStatusCode.Gone);
        
        var apiResponse = await response2.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceMaxUsed));
        
        await using var dbContext = await CreateDbContext();
        
        var invitationEntity = await dbContext.Invitations
            .Where(i => i.Id == invitationId)
            .SingleAsync();

        invitationEntity.MaxUses.Should().Be(1);
        invitationEntity.CurrentUses.Should().Be(1);
    }
    
    [Test]
    public async Task JoinServerWithInvitation_ExpiredInvitation_Returns410() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: null, expireAfter: InvitationExpireAfter.FiveMinutes);
        
        FakeTimeProvider.SetUtcNow(FakeTimeProvider.GetUtcNow() + TimeSpan.FromMinutes(15));
        
        await SetAntiforgeryToken(clients[1]);
        using var response = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response.StatusCode.Should().Be(HttpStatusCode.Gone);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceExpired));
    }
}
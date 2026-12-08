using Conflux.Application.Enums;
using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class JoinServerWithInvitationTests : IntegrationTestsBase {
    [Test]
    public async Task JoinServerWithInvitation_NoInvitation_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 1);
        
        using var response = await client.PostAsync("api/invitations/__NonExistingInvitation/join", null);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Invitation");
    }
    
    [Test]
    public async Task JoinServerWithInvitation_Successful_ExecutesExpectedWorkflow() {
        const int maxUses = 3;
        
        (var clients, var serverDto) = await QuickSetupServerScenario(2, 0, "TestServer");
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: maxUses);

        var anotherParticipantClient = Factory.CreateClient();
        await LoginUser(anotherParticipantClient, 2);

        var ownerHub = await CreateHubConnection(clients[0]);
        
        TaskCompletionSource<FriendRequestAcceptedEvent> userJoinedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ownerHub.On<FriendRequestAcceptedEvent>(nameof(IConfluxClient.UserJoinedServer), @event => {
            userJoinedTcs.TrySetResult(@event);
        });

        var participantHub = await CreateHubConnection(clients[1]);

        TaskCompletionSource<JoinedServerEvent> joinedServerTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        participantHub.On<JoinedServerEvent>(nameof(IConfluxClient.JoinedServer), @event => {
            joinedServerTcs.TrySetResult(@event);
        });
        
        var participantHub2 = await CreateHubConnection(anotherParticipantClient);

        TaskCompletionSource<JoinedServerEvent> joinedServerTcs2 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        participantHub2.On<JoinedServerEvent>(nameof(IConfluxClient.JoinedServer), @event => {
            joinedServerTcs2.TrySetResult(@event);
        });
        
        using var response = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        Func<Task> task1 = () => userJoinedTcs.Task;
        await task1.Should().CompleteWithinAsync(3.Seconds(), "JoinServerWithInvitation should broadcast UserJoinedServer to Owner or any members with ManageMembers role");

        Func<Task> task2 = () => joinedServerTcs.Task;
        await task2.Should().CompleteWithinAsync(3.Seconds(), "JoinServerWithInvitation should not broadcast JoinedServer to joined connection");

        Func<Task> task3 = () => joinedServerTcs2.Task;
        await task3.Should().CompleteWithinAsync(3.Seconds(), "JoinServerWithInvitation should broadcast JoinedServer to other connections of same user");

        var memberUserId = GetUserId(2);
        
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
        (var clients, var serverDto) = await QuickSetupServerScenario(2, 0, "TestServer");
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: 3);
        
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
        (var clients, var serverDto) = await QuickSetupServerScenario(3, 0, "TestServer");
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: 1);
        
        using var response1 = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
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
        (var clients, var serverDto) = await QuickSetupServerScenario(2, 0, "TestServer");
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id, maxUses: null, expireAfter: InvitationExpireAfter.FiveMinutes);
        
        FakeTimeProvider.SetUtcNow(FakeTimeProvider.GetUtcNow() + TimeSpan.FromMinutes(15));
        
        using var response = await clients[1].PostAsync($"api/invitations/{invitationId}/join", null);
        response.StatusCode.Should().Be(HttpStatusCode.Gone);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceExpired));
    }
}
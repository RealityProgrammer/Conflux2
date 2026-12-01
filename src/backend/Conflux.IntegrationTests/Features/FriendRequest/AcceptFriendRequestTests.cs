using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.FriendRequest;

public sealed class AcceptFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task AcceptFriendRequest_NoFriendRequest_Returns400() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1, "TestUser");
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/accept");
                
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task AcceptFriendRequest_Successful_ExecutesExpectedWorkflows() {
        // setup the recipient and sender
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1, "TestUser1");
        
        var senderClient = Factory.CreateClient();
        var senderUser = await QuickSetupUser(senderClient, 2, "TestUser2");
        await using var hub = await CreateHubConnection(senderClient);
        
        TaskCompletionSource<FriendRequestAcceptedEvent> requestAcceptedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        
        hub.On<FriendRequestAcceptedEvent>(nameof(IConfluxClient.FriendRequestAccepted), @event => {
            requestAcceptedTcs.TrySetResult(@event);
        });
        
        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        // user 1 accept request
        await AcceptFriendRequest(recipientClient, requestId);

        var task = () => requestAcceptedTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "AcceptFriendRequest should have broadcast FriendRequestAccepted");
    
        (await requestAcceptedTcs.Task).AcceptorUserId.Should().Be(recipientUser.Id!.Value);
        
        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(r => r.SenderUserId == senderUser.Id && r.ReceiverUserId == recipientUser.Id)
            .Include(r => r.Conversation)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Accepted);
        friendRequest.Conversation.Should().NotBeNull();
    }

    [Test]
    public async Task AcceptFriendRequest_AcceptCanceledRequest_Returns409() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1, "TestUser");

        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        var testUser2 = await QuickSetupUser(senderClient, 2, "TestUser2");
        
        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        // user 2 cancel request
        await CancelFriendRequest(senderClient, requestId);

        // user 1 accept the canceled request
        await SetAntiforgeryToken(recipientClient);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
        using var response = await recipientClient.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Message.Should().Contain("cancel");
        
        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == recipientUser.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Canceled);
    }
    
    [Test]
    public async Task AcceptFriendRequest_AcceptRejectedRequest_Returns409() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1, "TestUser");

        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        var senderUser = await QuickSetupUser(senderClient, 2, "TestUser2");
        
        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        // user 1 reject the request
        await RejectFriendRequest(recipientClient, requestId);

        // user 1 try to accept the request
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
            using var response = await recipientClient.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Message.Should().Contain("reject");
        }
        
        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == senderUser.Id && q.ReceiverUserId == recipientUser.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Rejected);
    }
    
    [Test]
    public async Task AcceptFriendRequest_AcceptAcceptedRequest_Returns200() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1, "TestUser1");
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 2, "TestUser2");
        await using var hub = await CreateHubConnection(senderClient);
        
        TaskCompletionSource<FriendRequestAcceptedEvent> requestAcceptedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int duplicateEventCount = 0;
        
        hub.On<FriendRequestAcceptedEvent>(nameof(IConfluxClient.FriendRequestAccepted), @event => {
            if (!requestAcceptedTcs.Task.IsCompleted) {
                requestAcceptedTcs.TrySetResult(@event);
                return;
            }

            Interlocked.Increment(ref duplicateEventCount);
        });

        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        // user 1 accept request
         await AcceptFriendRequest(recipientClient, requestId);

        var task = () => requestAcceptedTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "AcceptFriendRequest should have broadcast FriendRequestAccepted");
    
        (await requestAcceptedTcs.Task).AcceptorUserId.Should().Be(recipientUser.Id!.Value);
        
        // accept request again
        await AcceptFriendRequest(recipientClient, requestId);

        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "accepting accepted request must not publish FriendRequestAccepted");
    }

    [Test]
    public async Task AcceptFriendRequest_WhenInvokedBySender_Returns403() {
        // setup user 1, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 1, "TestUser1");
        
        // setup user 2, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 2, "TestUser2");
        
        // initial friend request sending
        var requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
        using var response = await senderClient.SendAsync(request);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task AcceptFriendRequest_WhenInvokedByOutsider_Returns404() {
        // setup user 1, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 1, "TestUser1");
        
        // setup user 2, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 2, "TestUser2");
        
        // setup user 3
        var outsiderClient = Factory.CreateClient();
        await QuickSetupUser(outsiderClient, 3, "TestUser3");
        
        // initial friend request sending
        var requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        await SetAntiforgeryToken(outsiderClient);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
        using var response = await outsiderClient.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.FriendRequest;

public sealed class CancelFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task CancelFriendRequest_NoFriendRequest_Returns400() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1);
        
        await SetAntiforgeryToken(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/cancel");
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task CancelFriendRequest_Successful_ExecutesExpectedWorkflow() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        await using var hub = BuildHubConnection(recipientClient);
        
        TaskCompletionSource<FriendRequestCanceledEvent> requestCanceledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<FriendRequestCanceledEvent>(nameof(IConfluxClient.FriendRequestCanceled), @event => {
            requestCanceledTcs.TrySetResult(@event);
        });

        await StartHubConnection(hub, recipientClient);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        var senderUser = await QuickSetupUser(senderClient, 2);

        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        // user 2 cancel request
        await CancelFriendRequest(senderClient, requestId);

        Func<Task> task = () => requestCanceledTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "CancelFriendRequest should broadcast FriendRequestCanceled");
    
        (await requestCanceledTcs.Task).SenderUserId.Should().Be(senderUser.Id!.Value);
        
        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == senderUser.Id && q.ReceiverUserId == recipientUser.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Canceled);
    }

    [Test]
    public async Task CancelFriendRequest_CancelCanceledRequest_Returns200() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        await using var hub = BuildHubConnection(recipientClient);
        
        TaskCompletionSource<FriendRequestCanceledEvent> requestCanceledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int duplicateEventCount = 0;
        
        hub.On<FriendRequestCanceledEvent>(nameof(IConfluxClient.FriendRequestCanceled), @event => {
            if (!requestCanceledTcs.Task.IsCompleted) {
                requestCanceledTcs.TrySetResult(@event);
                return;
            }

            Interlocked.Increment(ref duplicateEventCount);
        });

        await StartHubConnection(hub, recipientClient);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 2);

        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        // user 2 do initial cancel request
        await CancelFriendRequest(senderClient, requestId);
        
        // user 2 do second cancel request
        await CancelFriendRequest(senderClient, requestId);
        
        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "cancelling canceled request must not publish FriendRequestCanceled");
    }
    
    [Test]
    [Arguments("reject"), Arguments("accept")]
    public async Task CancelFriendRequest_CancelAcceptedOrRejectedRequest_Returns409(string action) {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        await using var hub = BuildHubConnection(recipientClient);
        
        TaskCompletionSource<FriendRequestCanceledEvent> requestCanceledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int duplicateEventCount = 0;
        
        hub.On<FriendRequestCanceledEvent>(nameof(IConfluxClient.FriendRequestCanceled), @event => {
            if (!requestCanceledTcs.Task.IsCompleted) {
                requestCanceledTcs.TrySetResult(@event);
                return;
            }

            Interlocked.Increment(ref duplicateEventCount);
        });

        await StartHubConnection(hub, recipientClient);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 2);
        
        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        // user 1 accept or reject user 2 request
        {
            await SetAntiforgeryToken(recipientClient);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/{action}");
            using var response = await recipientClient.SendAsync(request);
        
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        
        // user 2 cancel request
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
            using var response = await senderClient.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Message.Should().Contain(action);
        }
    }
    
    [Test]
    public async Task CancelFriendRequest_WhenInvokedByRecipient_Returns403() {
        // setup user 1, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 1);
        
        // setup user 2, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 2);
        
        // initial friend request sending
        var requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        await SetAntiforgeryToken(recipientClient);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
        using var response = await recipientClient.SendAsync(request);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task CancelFriendRequest_WhenInvokedByOutsider_Returns404() {
        // setup user 1, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 1);
        
        // setup user 2, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 2);
        
        // setup user 3, the outsider
        var outsiderClient = Factory.CreateClient();
        await QuickSetupUser(outsiderClient, 3);
        
        // initial friend request sending
        var requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        await SetAntiforgeryToken(outsiderClient);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
        using var response = await outsiderClient.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
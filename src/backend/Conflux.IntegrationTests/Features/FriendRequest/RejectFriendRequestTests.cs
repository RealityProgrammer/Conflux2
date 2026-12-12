using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.FriendRequest;

public sealed class RejectFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task RejectFriendRequest_NoFriendRequest_Returns400() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/reject");
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task RejectFriendRequest_Successful_ExecutesExpectedWorkflow() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        var senderUser = await QuickSetupUser(senderClient, 2);
        
        await using var hub = BuildHubConnection(senderClient);
        
        TaskCompletionSource<FriendRequestRejectedEvent> requestRejectedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<FriendRequestRejectedEvent>(nameof(IConfluxClient.FriendRequestRejected), @event => {
            requestRejectedTcs.TrySetResult(@event);
        });

        await StartHubConnection(hub, senderClient);

        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        // user 1 reject request
        await RejectFriendRequest(recipientClient, requestId);

        Func<Task> task = () => requestRejectedTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "RejectFriendRequest should broadcast FriendRequestRejected");
    
        (await requestRejectedTcs.Task).RejecterUserId.Should().Be(recipientUser.Id!.Value);
        
        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == senderUser.Id && q.ReceiverUserId == recipientUser.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Rejected);
    }

    [Test]
    public async Task RejectFriendRequest_RejectRejectedRequest_ExecutesExpectedWorkflow() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 2);
        
        await using var hub = BuildHubConnection(senderClient);
        
        TaskCompletionSource<FriendRequestRejectedEvent> requestRejectedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int duplicateEventCount = 0;
        
        hub.On<FriendRequestRejectedEvent>(nameof(IConfluxClient.FriendRequestRejected), @event => {
            if (!requestRejectedTcs.Task.IsCompleted) {
                requestRejectedTcs.TrySetResult(@event);
                return;
            }
            
            Interlocked.Increment(ref duplicateEventCount);
        });

        await StartHubConnection(hub, senderClient);

        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        // user 1 reject request
        await RejectFriendRequest(recipientClient, requestId);
        
        // user 1 reject request again
        await RejectFriendRequest(recipientClient, requestId);

        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "rejecting rejected request must not publish FriendRequestRejected");
    }
    
    [Test]
    public async Task RejectFriendRequest_RejectAcceptedRequest_Returns409() {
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

        // user 1 accept the request
        await AcceptFriendRequest(recipientClient, requestId);

        // user 1 reject the request
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
        using var response = await recipientClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Message.Should().Contain("accept");
    }
    
    [Test]
    public async Task RejectFriendRequest_RejectCanceledRequest_Returns409() {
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

        // user 2 cancel the request
        await CancelFriendRequest(senderClient, requestId);
        
        // user 1 reject the request
        await SetAntiforgeryToken(recipientClient);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(recipientUser.Id!.Value));
                    
        using var response = await recipientClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Message.Should().Contain("cancel");
    }
    
    [Test]
    public async Task RejectFriendRequest_WhenInvokedBySender_Returns403() {
        // setup user 1, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 1);
        
        // setup user 2, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 2);
        
        // initial friend request sending
        var requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
        using var response = await senderClient.SendAsync(request);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task RejectFriendRequest_WhenInvokedByOutsider_Returns404() {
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
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
        using var response = await outsiderClient.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
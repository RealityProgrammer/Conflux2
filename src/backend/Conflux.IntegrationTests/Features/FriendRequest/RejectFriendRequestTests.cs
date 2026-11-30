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
        
        await QuickSetupUser(client, 1, "TestUser");
        
        var csrfToken = await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/reject");
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task RejectFriendRequest_Successful_ExecutesExpectedWorkflows() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        
        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestRejectedEvent> requestRejectedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        
        hub.On<FriendRequestRejectedEvent>(nameof(IConfluxClient.FriendRequestRejected), @event => {
            requestRejectedTcs.TrySetResult(@event);
        });

        // user 2 send request to user 1
        (Guid requestId, _) = await SendFriendRequest(client, testUser1.Id!.Value);
        
        // user 1 reject request
        testUser1 = await LoginUser(client, 1);
        await RejectFriendRequest(client, requestId);

        var task = () => requestRejectedTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "RejectFriendRequest should have broadcast FriendRequestRejected");
    
        (await requestRejectedTcs.Task).RejecterUserId.Should().Be(testUser1.Id!.Value);
        
        await using var dbContext = await CreateVerificationDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Rejected);
    }

    [Test]
    public async Task RejectFriendRequest_RejectRejectedRequest_ExecutesExpectedWorkflows() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        
        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestRejectedEvent> requestRejectedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int duplicateEventCount = 0;
        
        hub.On<FriendRequestRejectedEvent>(nameof(IConfluxClient.FriendRequestRejected), @event => {
            if (!requestRejectedTcs.Task.IsCompleted) {
                requestRejectedTcs.TrySetResult(@event);
                return;
            }
            
            Interlocked.Increment(ref duplicateEventCount);
        });

        // user 2 send request to user 1
        (Guid requestId, _) = await SendFriendRequest(client, testUser1.Id!.Value);
        
        // user 1 reject request
        testUser1 = await LoginUser(client, 1);
        await RejectFriendRequest(client, requestId);
        
        // user 1 reject request again
        await RejectFriendRequest(client, requestId);

        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "rejecting rejected request must not publish FriendRequestRejected");
    }
    
    [Test]
    public async Task RejectFriendRequest_RejectAcceptedRequest_Returns409() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestCanceledEvent> requestCanceledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int duplicateEventCount = 0;
        
        hub.On<FriendRequestCanceledEvent>(nameof(IConfluxClient.FriendRequestCanceled), @event => {
            if (!requestCanceledTcs.Task.IsCompleted) {
                requestCanceledTcs.TrySetResult(@event);
                return;
            }

            Interlocked.Increment(ref duplicateEventCount);
        });
        
        // setup user 2, the sender
        await QuickSetupUser(client, 2, "TestUser2");

        // user 2 send request to user 1
        (Guid requestId, _) = await SendFriendRequest(client, testUser1.Id!.Value);

        // user 1 accept the request
        await LoginUser(client, 1);
        string user1CsrfToken = await AcceptFriendRequest(client, requestId);

        // user 1 reject the request
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
            request.Headers.Add("X-CSRF-TOKEN", user1CsrfToken);
            
            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Message.Should().Contain("accept");
        }
    }
    
    [Test]
    public async Task RejectFriendRequest_RejectCanceledRequest_Returns409() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestCanceledEvent> requestCanceledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int duplicateEventCount = 0;
        
        hub.On<FriendRequestCanceledEvent>(nameof(IConfluxClient.FriendRequestCanceled), @event => {
            if (!requestCanceledTcs.Task.IsCompleted) {
                requestCanceledTcs.TrySetResult(@event);
                return;
            }

            Interlocked.Increment(ref duplicateEventCount);
        });
        
        // setup user 2, the sender
        await QuickSetupUser(client, 2, "TestUser2");

        // user 2 send request to user 1
        (Guid requestId, string user2CsrfToken) = await SendFriendRequest(client, testUser1.Id!.Value);

        // user 2 cancel the request
        await CancelFriendRequest(client, requestId, user2CsrfToken);
        
        // user 1 reject the request
        {
            await LoginUser(client, 1);
            
            string csrfToken = await RequestAntiforgeryToken(client);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
            request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser1.Id!.Value));
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Message.Should().Contain("cancel");
        }
    }
}
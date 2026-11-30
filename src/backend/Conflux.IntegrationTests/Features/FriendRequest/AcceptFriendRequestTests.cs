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
        
        var csrfToken = await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/accept");
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task AcceptFriendRequest_Successful_ExecutesExpectedWorkflows() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        
        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestAcceptedEvent> requestAcceptedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        
        hub.On<FriendRequestAcceptedEvent>(nameof(IConfluxClient.FriendRequestAccepted), @event => {
            requestAcceptedTcs.TrySetResult(@event);
        });
        
        // user 2 send request to user 1
        (Guid requestId, _) = await SendFriendRequest(client, testUser1.Id!.Value);

        // user 1 accept request
        testUser1 = await LoginUser(client, 1);

        await AcceptFriendRequest(client, requestId);

        var task = () => requestAcceptedTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "AcceptFriendRequest should have broadcast FriendRequestAccepted");
    
        (await requestAcceptedTcs.Task).AcceptorUserId.Should().Be(testUser1.Id!.Value);
        
        await using var dbContext = await CreateVerificationDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Accepted);
    }

    [Test]
    public async Task AcceptFriendRequest_AcceptCanceledRequest_Returns409() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser");

        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        
        // user 2 send request to user 1
        (Guid requestId, string user2CsrfToken) = await SendFriendRequest(client, testUser1.Id!.Value);

        // user 2 cancel request
        await CancelFriendRequest(client, requestId, user2CsrfToken);

        // user 1 accept the canceled request
        {
            testUser1 = await LoginUser(client, 1);
            
            var user1CsrfToken = await RequestAntiforgeryToken(client);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
            request.Headers.Add("X-CSRF-TOKEN", user1CsrfToken);
            
            using var response = await client.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Message.Should().Contain("cancel");
        }
        
        await using var dbContext = await CreateVerificationDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Canceled);
    }
    
    [Test]
    public async Task AcceptFriendRequest_AcceptRejectedRequest_Returns409() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser");

        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        
        // user 2 send request to user 1
        (Guid requestId, _) = await SendFriendRequest(client, testUser1.Id!.Value);

        // user 1 reject the request
        testUser1 = await LoginUser(client, 1);
        string user1CsrfToken = await RejectFriendRequest(client, requestId);

        // user 1 try to accept the request
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
            request.Headers.Add("X-CSRF-TOKEN", user1CsrfToken);
            
            using var response = await client.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Message.Should().Contain("reject");
        }
        
        await using var dbContext = await CreateVerificationDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Rejected);
    }
    
    [Test]
    public async Task AcceptFriendRequest_AcceptAcceptedRequest_Returns200() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        
        // setup user 2, the sender
        await QuickSetupUser(client, 2, "TestUser2");
        await using var hub = await CreateHubConnection(client);
        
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
        (Guid requestId, _) = await SendFriendRequest(client, testUser1.Id!.Value);
        
        // user 1 accept request
        testUser1 = await LoginUser(client, 1);
        string user1CsrfToken = await AcceptFriendRequest(client, requestId);

        var task = () => requestAcceptedTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "AcceptFriendRequest should have broadcast FriendRequestAccepted");
    
        (await requestAcceptedTcs.Task).AcceptorUserId.Should().Be(testUser1.Id!.Value);
        
        // accept request again
        await AcceptFriendRequest(client, requestId, user1CsrfToken);

        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "accepting accepted request must not publish FriendRequestAccepted");
    }
}
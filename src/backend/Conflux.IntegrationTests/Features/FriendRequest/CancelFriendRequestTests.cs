using Conflux.Application.Dto;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.FriendRequest;

public sealed class CancelFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task CancelFriendRequest_NoFriendRequest_Returns400() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1, "TestUser");
        
        var csrfToken = await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/cancel");
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
    
    [Test]
    public async Task CancelFriendRequest_Successful_ExecutesExpectedWorkflows() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestCanceledEvent> requestCanceledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        
        hub.On<FriendRequestCanceledEvent>(nameof(IConfluxClient.FriendRequestCanceled), @event => {
            requestCanceledTcs.TrySetResult(@event);
        });
        
        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");

        // user 2 send request to user 1
        (Guid requestId, string csrfToken) = await SendFriendRequest(client, testUser1.Id!.Value);

        // user 2 cancel request
        await CancelFriendRequest(client, requestId, csrfToken);

        var task = () => requestCanceledTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "CancelFriendRequest should have broadcast FriendRequestCanceled");
    
        (await requestCanceledTcs.Task).SenderUserId.Should().Be(testUser2.Id!.Value);
        
        await using var dbContext = await CreateVerificationDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Canceled);
    }

    [Test]
    public async Task CancelFriendRequest_CancelCanceledRequest_Returns200() {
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
        (Guid requestId, string csrfToken) = await SendFriendRequest(client, testUser1.Id!.Value);
        
        // user 2 do initial cancel request
        await CancelFriendRequest(client, requestId, csrfToken);
        
        // user 2 do second cancel request
        await CancelFriendRequest(client, requestId, csrfToken);
        
        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "cancelling canceled request must not publish FriendRequestCanceled");
    }
    
    [Test]
    [Arguments("reject"), Arguments("accept")]
    public async Task CancelFriendRequest_CancelAcceptedOrRejectedRequest_Returns409(string action) {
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
        
        // user 1 accept or reject user 2 request
        {
            await LoginUser(client, 1);
            
            string csrfToken = await RequestAntiforgeryToken(client);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/{action}");
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);

            using var response = await client.SendAsync(request);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        
        // user 2 cancel request
        {
            await LoginUser(client, 2);
            
            string csrfToken = await RequestAntiforgeryToken(client);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
            using var response = await client.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Message.Should().Contain(action);
        }
    }
}
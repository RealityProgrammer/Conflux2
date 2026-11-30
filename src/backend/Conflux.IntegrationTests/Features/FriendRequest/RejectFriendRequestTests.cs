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

        Guid requestId;
        
        // user 2 send request to user 1
        {
            var csrfToken = await RequestAntiforgeryToken(client);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
            request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser1.Id!.Value));
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);

            using var response = await client.SendAsync(request);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<SendFriendRequestResult>>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Error.Code.Should().BeNullOrEmpty();
            apiResponse.Data.Should().NotBeNull();
            apiResponse.Data.RelationshipStatus.Should().Be(UserRelationshipStatus.OutcomingRequest);

            requestId = apiResponse.Data.FriendRequestId;
        }
        
        // user 1 reject request
        {
            testUser1 = await LoginUser(client, 1);
            
            var csrfToken = await RequestAntiforgeryToken(client);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
            using var response = await client.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            
            var task = () => requestRejectedTcs.Task;
            await task.Should().CompleteWithinAsync(3.Seconds(), "RejectFriendRequest should have broadcast FriendRequestRejected");
        
            (await requestRejectedTcs.Task).RejecterUserId.Should().Be(testUser1.Id!.Value);
        }
        
        await using var dbContext = await CreateVerificationDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Rejected);
    }
}
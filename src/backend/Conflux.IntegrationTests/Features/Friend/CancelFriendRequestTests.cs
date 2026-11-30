using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Friend;

public sealed class CancelFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task CancelFriendRequest_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task CancelFriendRequest_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsync($"api/friend-requests/{Guid.Empty}/cancel", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task CancelFriendRequest_NoInitialProfile_Returns403() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        await LoginUser(client, 1);
        
        using var response = await client.PostAsync($"api/friend-requests/{Guid.Empty}/cancel", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task CancelFriendRequest_NoAntiforgeryToken_Returns401() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1, "TestUser");

        using var response = await client.PostAsync($"api/friend-requests/{Guid.Empty}/cancel", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
    
    [Test]
    public async Task CancelFriendRequest_NoRequest_Returns400() {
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
        var testUser1 = await QuickSetupUser(client, 1, "TestUser");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestCanceledEvent> requestCanceledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        
        hub.On<FriendRequestCanceledEvent>(nameof(IConfluxClient.FriendRequestCanceled), @event => {
            requestCanceledTcs.TrySetResult(@event);
        });
        
        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");

        Guid requestId;
        string csrfToken;
        
        // send request
        {
            csrfToken = await RequestAntiforgeryToken(client);
            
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
        
        // cancel request
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
            using var response = await client.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            
            var task = () => requestCanceledTcs.Task;
            await task.Should().CompleteWithinAsync(3.Seconds(), "CancelFriendRequest should have broadcast FriendRequestCanceled");
        
            (await requestCanceledTcs.Task).SenderUserId.Should().Be(testUser2.Id!.Value);
        }
        
        await using var dbContext = await CreateVerificationDbContext();
        
        FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Canceled);
    }

    [Test]
    public async Task CancelFriendRequest_CancelCanceledRequest_Returns200() {
        var client = Factory.CreateClient();
        
        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser");

        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");

        Guid requestId;
        string csrfToken;
        
        // send request
        {
            csrfToken = await RequestAntiforgeryToken(client);
            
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
        
        // initial cancel request
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
            using var response = await client.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        
        // second cancel request
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
            using var response = await client.SendAsync(request);
            
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }
}
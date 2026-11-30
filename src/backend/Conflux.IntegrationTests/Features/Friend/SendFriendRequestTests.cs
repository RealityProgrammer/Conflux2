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

public sealed class SendFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task SendFriendRequest_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task SendFriendRequest_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendFriendRequest_NoInitialProfile_Returns403() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        await LoginUser(client, 1);
        
        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendFriendRequest_NoAntiforgeryToken_Returns401() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1, "TestUser");

        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
    
    [Test]
    public async Task SendFriendRequest_NoRecipient_Returns404() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1, "TestUser");
        
        var csrfToken = await RequestAntiforgeryToken(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(Guid.Empty));
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("User");
    }
    
    [Test]
    public async Task SendFriendRequest_SelfAction_Returns400() {
        var client = Factory.CreateClient();
        
        var testUser = await QuickSetupUser(client, 1, "TestUser");

        var csrfToken = await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser.Id!.Value));
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.DisallowSelfAction));
    }
    
    [Test]
    public async Task SendFriendRequest_RecipientUnverifiedAccount_Returns404() {
        var client = Factory.CreateClient();

        await CreateUser(client, 2);
        var testUser2 = await LoginUser(client, 2); // generate id
        
        await QuickSetupUser(client, 1, "TestUser");

        var csrfToken = await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser2.Id!.Value));
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain(testUser2.Id.ToString());
    }
    
    [Test]
    public async Task SendFriendRequest_RecipientNoInitialProfile_Returns404() {
        var client = Factory.CreateClient();

        await CreateUser(client, 2);
        var testUser2 = await LoginUser(client, 2); // generate id
        
        await QuickSetupUser(client, 1, "TestUser");

        var csrfToken = await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser2.Id!.Value));
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain(testUser2.Id.ToString());
    }
    
    [Test]
    public async Task SendFriendRequest_Successful_ExecutesExpectedWorkflows() {
        var client = Factory.CreateClient();

        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestReceivedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        hub.On<FriendRequestReceivedEvent>(nameof(IConfluxClient.FriendRequestReceived), @event => {
            eventReceived.TrySetResult(@event);
        });
        
        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        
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
        
        var waitEvent = () => eventReceived.Task;
        await waitEvent.Should().CompleteWithinAsync(3.Seconds(), "SendFriendRequest should have broadcast FriendRequestReceived");
        
        (await eventReceived.Task).SenderUserId.Should().Be(testUser2.Id!.Value);

        await using var dbContext = await CreateVerificationDbContext();
        
        FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Pending);
    }
    
    [Test]
    public async Task SendFriendRequest_DuplicateSuccessfulRequest_ExecutesExpectedWorkflows() {
        var client = Factory.CreateClient();

        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        await using var hub = await CreateHubConnection(client);
        
        TaskCompletionSource<FriendRequestReceivedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        var duplicateEventCount = 0;
        
        hub.On<FriendRequestReceivedEvent>(nameof(IConfluxClient.FriendRequestReceived), @event => {
            if (!eventReceived.Task.IsCompleted) {
                eventReceived.TrySetResult(@event);
                return;
            }
            
            Interlocked.Increment(ref duplicateEventCount);
        });
        
        // setup user 2, the sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        
        var csrfToken = await RequestAntiforgeryToken(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser1.Id!.Value));
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        using var response1 = await client.SendAsync(request);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var waitEvent = () => eventReceived.Task;
        await waitEvent.Should().CompleteWithinAsync(3.Seconds(), "SendFriendRequest should have broadcast FriendRequestReceived");
        
        (await eventReceived.Task).SenderUserId.Should().Be(testUser2.Id!.Value);
        
        await using var dbContext = await CreateVerificationDbContext();
        
        FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Pending);
        
        using var duplicateRequest = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        duplicateRequest.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser1.Id!.Value));
        duplicateRequest.Headers.Add("X-CSRF-TOKEN", csrfToken);
        
        using var response2 = await client.SendAsync(duplicateRequest);

        response2.StatusCode.Should().Be(HttpStatusCode.OK);

        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "duplicate requests must not publish FriendRequestReceived");
        
        friendRequest = await dbContext.FriendRequests
            .Where(q => 
                q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id ||
                q.SenderUserId == testUser1.Id && q.ReceiverUserId == testUser2.Id
            )
            .SingleAsync();

        friendRequest.Status.Should().Be(FriendRequestStatus.Pending);
    }
    
    [Test]
    public async Task SendFriendRequest_BackAndForthRequest_AutoAcceptAndExecutesExpectedWorkflows() {
        var client = Factory.CreateClient();

        // setup user 1, the initial recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        await using var user1Hub = await CreateHubConnection(client);

        // setup user 2, the initial sender
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        await using var user2Hub = await CreateHubConnection(client);
        
        // user2 would listen to accepted event
        TaskCompletionSource<FriendRequestAcceptedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        
        user2Hub.On<FriendRequestAcceptedEvent>(nameof(IConfluxClient.FriendRequestAccepted), @event => {
            eventReceived.TrySetResult(@event);
        });
        
        // user 2 send request to user 1
        {
            var csrfToken = await RequestAntiforgeryToken(client);

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
            request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser1.Id!.Value));
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);

            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        
        // user 1 send request to user 2
        {
            await LoginUser(client, 1);
            
            var csrfToken = await RequestAntiforgeryToken(client);

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
            request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser2.Id!.Value));
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);

            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        
        var waitEvent = () => eventReceived.Task;
        await waitEvent.Should().CompleteWithinAsync(3.Seconds(), "SendFriendRequest from user 1 to user 2 should have broadcast FriendRequestAccepted");

        (await eventReceived.Task).AcceptorUserId.Should().Be(testUser1.Id!.Value);
        
        await using var dbContext = await CreateVerificationDbContext();
        
        FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == testUser2.Id && q.ReceiverUserId == testUser1.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Accepted);
    }
    
    [Test]
    public async Task SendFriendRequest_SendAfterAccepted_Returns409() {
        var client = Factory.CreateClient();

        // setup user 1, the recipient
        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        
        // setup user 2, the sender
        await QuickSetupUser(client, 2, "TestUser2");
        
        // 2 send request to 1
        Guid friendRequestId;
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

            friendRequestId = apiResponse.Data.FriendRequestId;
        }

        // login as 1 to accept the request
        {
            testUser1 = await LoginUser(client, 1);
            
            var csrfToken = await RequestAntiforgeryToken(client);

            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{friendRequestId}/accept");
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        
        // login as 2 and send another request to 1.
        {
            await LoginUser(client, 2);
            
            var csrfToken = await RequestAntiforgeryToken(client);

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
            request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser1.Id!.Value));
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);

            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }
    }
}
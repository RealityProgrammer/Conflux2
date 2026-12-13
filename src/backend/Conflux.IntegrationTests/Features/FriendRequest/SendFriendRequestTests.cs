using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.FriendRequest;

public sealed class SendFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task SendFriendRequest_NoRecipient_Returns404() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1);

        await SetAntiforgeryToken(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(Guid.Empty));

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("User");
    }
    
    [Test]
    public async Task SendFriendRequest_SelfAction_Returns400() {
        var client = Factory.CreateClient();
        
        var testUser = await QuickSetupUser(client, 1);

        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser.Id!.Value));
                
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.DisallowSelfAction));
    }
    
    [Test]
    public async Task SendFriendRequest_RecipientUnverifiedAccount_Returns404() {
        // setup users
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 1);

        var recipientClient = Factory.CreateClient();
        var recipientUser = await CreateAndAuthenticateUser(recipientClient, 2);
        
        // user 1 send request to user 2
        await SetAntiforgeryToken(senderClient);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(recipientUser.Id!.Value));
                
        using var response = await senderClient.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain(recipientUser.Id.ToString());
    }
    
    [Test]
    public async Task SendFriendRequest_RecipientNoInitialProfile_Returns404() {
        var client = Factory.CreateClient();

        var testUser2 = await CreateAndAuthenticateUser(client, 2);
        
        await QuickSetupUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser2.Id!.Value));
                
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain(testUser2.Id.ToString());
    }
    
    [Test]
    public async Task SendFriendRequest_Successful_ExecutesExpectedWorkflow() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        await using var hub = BuildHubConnection(recipientClient);
        
        TaskCompletionSource<FriendRequestReceivedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<FriendRequestReceivedEvent>(nameof(IConfluxClient.FriendRequestReceived), @event => {
            eventReceived.TrySetResult(@event);
        });

        await StartHubConnection(hub, recipientClient);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        var senderUser = await QuickSetupUser(senderClient, 2);

        _ = SendFriendRequest(senderClient, recipientUser.Id!.Value);
 
        var waitEvent = () => eventReceived.Task;
        await waitEvent.Should().CompleteWithinAsync(3.Seconds(), "SendFriendRequest should broadcast FriendRequestReceived");
        
        (await eventReceived.Task).SenderUserId.Should().Be(senderUser.Id!.Value);

        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == senderUser.Id && q.ReceiverUserId == recipientUser.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Pending);
    }
    
    [Test]
    public async Task SendFriendRequest_DuplicateSuccessfulRequest_ExecutesExpectedWorkflow() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        await using var hub = BuildHubConnection(recipientClient);
        
        TaskCompletionSource<FriendRequestReceivedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var duplicateEventCount = 0;
        
        hub.On<FriendRequestReceivedEvent>(nameof(IConfluxClient.FriendRequestReceived), @event => {
            if (!eventReceived.Task.IsCompleted) {
                eventReceived.TrySetResult(@event);
                return;
            }
            
            Interlocked.Increment(ref duplicateEventCount);
        });

        await StartHubConnection(hub, recipientClient);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        var senderUser = await QuickSetupUser(senderClient, 2);

        // user 2 send request to user 1
        Guid requestId1 = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        var waitEvent = () => eventReceived.Task;
        await waitEvent.Should().CompleteWithinAsync(3.Seconds(), "SendFriendRequest should broadcast FriendRequestReceived");
        
        (await eventReceived.Task).SenderUserId.Should().Be(senderUser.Id!.Value);
        
        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == senderUser.Id && q.ReceiverUserId == recipientUser.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Pending);
        
        // user 2 try send another request to user 1
        Guid requestId2 = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        await Task.Delay(300.Milliseconds());
        Volatile.Read(in duplicateEventCount).Should().Be(0, "duplicate requests must not publish FriendRequestReceived");

        requestId1.Should().Be(requestId2);
        
        friendRequest = await dbContext.FriendRequests
            .Where(q => 
                q.SenderUserId == senderUser.Id && q.ReceiverUserId == recipientUser.Id ||
                q.SenderUserId == recipientUser.Id && q.ReceiverUserId == senderUser.Id
            )
            .SingleAsync();

        friendRequest.Status.Should().Be(FriendRequestStatus.Pending);
    }
    
    [Test]
    public async Task SendFriendRequest_BackAndForthRequest_AutoAcceptAndExecutesExpectedWorkflow() {
        // setup user 1, the initial recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        var senderUser = await QuickSetupUser(senderClient, 2);
        
        await using var user2Hub = BuildHubConnection(senderClient);
        
        // user2 would listen to accepted event
        TaskCompletionSource<FriendRequestAcceptedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<FriendRequestAcceptedEvent>(nameof(IConfluxClient.FriendRequestAccepted), @event => {
            eventReceived.TrySetResult(@event);
        });

        await StartHubConnection(user2Hub, senderClient);
        
        // user 2 send request to user 1
        _ = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        
        // user 1 send request to user 2
        {
            await SetAntiforgeryToken(recipientClient);

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
            request.Content = JsonContent.Create(new FriendRequestController.SendRequest(senderUser.Id!.Value));
            
            using var response = await recipientClient.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            
            var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<SendFriendRequestResult>>(DefaultSerializerOptions);
            apiResponse.Should().NotBeNull();
            apiResponse.Data.Should().NotBeNull();
            apiResponse.Data.RelationshipStatus.Should().Be(UserRelationshipStatus.Friended);
        }
        
        var waitEvent = () => eventReceived.Task;
        await waitEvent.Should().CompleteWithinAsync(3.Seconds(), "SendFriendRequest from user 1 to user 2 should broadcast FriendRequestAccepted");

        (await eventReceived.Task).AcceptorUserId.Should().Be(recipientUser.Id!.Value);
        
        await using var dbContext = await CreateDbContext();
        
        Domain.Entities.FriendRequest friendRequest = await dbContext.FriendRequests
            .Where(q => q.SenderUserId == senderUser.Id && q.ReceiverUserId == recipientUser.Id)
            .SingleAsync();
            
        friendRequest.Status.Should().Be(FriendRequestStatus.Accepted);
    }
    
    [Test]
    public async Task SendFriendRequest_SendAfterAccepted_Returns409() {
        // setup user 1, the recipient
        var recipientClient = Factory.CreateClient();
        var recipientUser = await QuickSetupUser(recipientClient, 1);
        
        // setup user 2, the sender
        var senderClient = Factory.CreateClient();
        await QuickSetupUser(senderClient, 2);
        
        // user 2 send request to user 1
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);

        // login as 1 to accept the request
        await AcceptFriendRequest(recipientClient, requestId);
        
        // login as 2 and send another request to 1.
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(recipientUser.Id!.Value));
        
        using var response = await senderClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
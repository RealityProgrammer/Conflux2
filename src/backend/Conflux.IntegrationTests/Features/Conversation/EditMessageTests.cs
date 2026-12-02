using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Conversation;
using Conflux.WebApi.Notifications.Conversation;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class EditMessageTests : IntegrationTestsBase {
    [Test]
    public async Task EditMessage_NoConversation_Returns400() {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1, "TestUser");
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>();
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Conversation");
    }

    [Test]
    public async Task EditMessage_NoMessage_Returns400() {
        // setup 2 users and friendship between them
        var client1 = Factory.CreateClient();
        await QuickSetupUser(client1, 1, "TestUser1");
        
        var client2 = Factory.CreateClient();
        var testUser2 = await QuickSetupUser(client2, 2, "TestUser2");

        await using var dbContext = await CreateDbContext();
        
        Guid requestId = await SendFriendRequest(client1, testUser2.Id!.Value);
        await AcceptFriendRequest(client2, requestId);
        
        var conversationId = await dbContext.Conversations
            .Where(c => c.FriendRequestId == requestId)
            .Select(c => c.Id)
            .SingleAsync();
        
        await SetAntiforgeryToken(client1);
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{Guid.Empty}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>();
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Message");
    }
    
    [Test]
    public async Task EditMessage_WhenNotBySender_Returns403() {
        // setup 2 users and friendship between them
        var client1 = Factory.CreateClient();
        await QuickSetupUser(client1, 1, "TestUser1");
        
        var client2 = Factory.CreateClient();
        var testUser2 = await QuickSetupUser(client2, 2, "TestUser2");
        await using var user2Hub = await CreateHubConnection(client2);

        await using var dbContext = await CreateDbContext();
        
        Guid requestId = await SendFriendRequest(client1, testUser2.Id!.Value);
        await AcceptFriendRequest(client2, requestId);
        
        var conversationId = await dbContext.Conversations
            .Where(c => c.FriendRequestId == requestId)
            .Select(c => c.Id)
            .SingleAsync();
        
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        TaskCompletionSource<MessageEditedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        user2Hub.On<MessageEditedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });

        var message = await SendMessage(client1, conversationId, body: "Hello world");
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client2.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        Func<Task<MessageEditedEvent>> task = () => eventReceived.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "EditMessage should not broadcast MessageEdited when edited by non-sender");
    }
    
    [Test]
    public async Task EditMessage_Successful_ExecutesExpectedWorkflow() {
        // setup 2 users and friendship between them
        var client1 = Factory.CreateClient();
        await QuickSetupUser(client1, 1, "TestUser1");
        
        var client2 = Factory.CreateClient();
        var testUser2 = await QuickSetupUser(client2, 2, "TestUser2");
        await using var user2Hub = await CreateHubConnection(client2);

        await using var dbContext = await CreateDbContext();
        
        Guid requestId = await SendFriendRequest(client1, testUser2.Id!.Value);
        await AcceptFriendRequest(client2, requestId);
        
        var conversationId = await dbContext.Conversations
            .Where(c => c.FriendRequestId == requestId)
            .Select(c => c.Id)
            .SingleAsync();
        
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        TaskCompletionSource<MessageEditedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        user2Hub.On<MessageEditedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });

        var message = await SendMessage(client1, conversationId, body: "Hello world");
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        Func<Task<MessageEditedEvent>> task = () => eventReceived.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "EditMessage should broadcast MessageEdited");
    }
    
    [Test]
    public async Task EditMessage_WithMentioning_NotPublishMentioningNotification() {
        // setup 2 users and friendship between them
        var client1 = Factory.CreateClient();
        await QuickSetupUser(client1, 1, "TestUser1");
        
        var client2 = Factory.CreateClient();
        var testUser2 = await QuickSetupUser(client2, 2, "TestUser2");
        await using var user2Hub = await CreateHubConnection(client2);

        await using var dbContext = await CreateDbContext();
        
        Guid requestId = await SendFriendRequest(client1, testUser2.Id!.Value);
        await AcceptFriendRequest(client2, requestId);
        
        var conversationId = await dbContext.Conversations
            .Where(c => c.FriendRequestId == requestId)
            .Select(c => c.Id)
            .SingleAsync();
        
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        TaskCompletionSource<MessageMentionReceivedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        user2Hub.On<MessageMentionReceivedEvent>(nameof(IConfluxClient.MessageMentionReceived), @event => {
            eventReceived.TrySetResult(@event);
        });

        var message = await SendMessage(client1, conversationId, body: "Hello world");
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent($":u{testUser2.Id!.Value}:"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        Func<Task> task = () => eventReceived.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "EditMessage should not broadcast MessageMentionReceived");
    }
}
using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Conversation;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class PinMessageTests : IntegrationTestsBase {
    [Test]
    [Arguments("pin"), Arguments("unpin")]
    public async Task PinOrUnpin_NoConversation_Returns404(string action) {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1);
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}/{action}");
        SetIdempotencyKey(request);
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Conversation");
    }

    [Test]
    [Arguments("pin"), Arguments("unpin")]
    public async Task PinOrUnpin_NoMessage_Returns404(string action) {
        // setup 2 users and friendship between them
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await SetAntiforgeryToken(client1);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages/{Guid.Empty}/{action}");
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Message");
    }
    
    [Test]
    public async Task Pin_Successful_ExecutesExpectedWorkflow() {
        // setup 2 users and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();

        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageReceivedEvent> messageReceivedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageReceivedEvent>(nameof(IConfluxClient.MessageReceived), @event => {
            if (@event.Message.Type == MessageType.Pin) {
                messageReceivedTcs.TrySetResult(@event);
            }
        });
        
        TaskCompletionSource<MessagePinnedEvent> messagePinnedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessagePinnedEvent>(nameof(IConfluxClient.MessagePinned), @event => {
            messagePinnedTcs.TrySetResult(@event);
        });

        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        var sentMessage = await SendMessage(client1, conversationId, body: "message content");
        var pinnedMessage = await PinMessage(client1, conversationId, sentMessage.Id);
        
        pinnedMessage.Type.Should().Be(MessageType.Pin);
        pinnedMessage.Sender.Should().NotBeNull();
        pinnedMessage.Sender.Id.Should().Be(GetUserId(1));

        Func<Task> task1 = () => messageReceivedTcs.Task;
        await task1.Should().CompleteWithinAsync(3.Seconds(), "PinMessage should broadcast MessageReceivedEvent");
        
        Func<Task> task2 = () => messagePinnedTcs.Task;
        await task2.Should().CompleteWithinAsync(3.Seconds(), "PinMessage should broadcast MessagePinnedEvent");
        
        await using var dbContext = await CreateDbContext();

        var messageEntity = await dbContext.Messages
            .Where(m => m.Id == sentMessage.Id)
            .SingleAsync();

        messageEntity.PinnedAt.Should().NotBeNull();
    }
    
    [Test]
    public async Task Unpin_Successful_Returns200() {
        // setup 2 users and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();

        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageReceivedEvent> messageReceivedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageReceivedEvent>(nameof(IConfluxClient.MessageReceived), @event => {
            if (@event.Message.Type == MessageType.Unpin) {
                messageReceivedTcs.TrySetResult(@event);
            }
        });
        
        TaskCompletionSource<MessageUnpinnedEvent> messagePinnedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageUnpinnedEvent>(nameof(IConfluxClient.MessagePinned), @event => {
            messagePinnedTcs.TrySetResult(@event);
        });

        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        var sentMessage = await SendMessage(client1, conversationId, body: "message content");
        await PinMessage(client1, conversationId, sentMessage.Id);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages/{sentMessage.Id}/unpin");
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        var unpinnedMessage = apiResponse.Data;
        
        unpinnedMessage.Type.Should().Be(MessageType.Unpin);
        unpinnedMessage.Sender.Should().NotBeNull();
        unpinnedMessage.Sender.Id.Should().Be(GetUserId(1));
        
        Func<Task> task1 = () => messageReceivedTcs.Task;
        await task1.Should().CompleteWithinAsync(3.Seconds(), "UnpinMessage should broadcast MessageReceivedEvent");
        
        Func<Task> task2 = () => messagePinnedTcs.Task;
        await task2.Should().CompleteWithinAsync(3.Seconds(), "UnpinMessage should broadcast MessageUnpinnedEvent");
        
        await using var dbContext = await CreateDbContext();

        var messageEntity = await dbContext.Messages
            .Where(m => m.Id == sentMessage.Id)
            .SingleAsync();

        messageEntity.PinnedAt.Should().BeNull();
    }
    
    [Test]
    [Arguments("pin"), Arguments("unpin")]
    public async Task PinOrUnpin_Outsider_Returns403(string action) {
        // setup 2 users and friendship between them, and outsider client
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();

        var client3 = Factory.CreateClient();
        await QuickSetupUser(client3, 3);

        await SetAntiforgeryToken(client3);
        var message = await SendMessage(client1, conversationId, body: "message content");
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages/{message.Id}/{action}");
        SetIdempotencyKey(request);
        
        using var response = await client3.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
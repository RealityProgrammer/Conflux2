using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Conversation;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class DeleteMessageTests : IntegrationTestsBase {
    [Test]
    public async Task DeleteMessage_NoConversation_Returns404() {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1);
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}");
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Conversation");
    }

    [Test]
    public async Task DeleteMessage_NoMessage_Returns404() {
        // setup 2 users and friendship between them
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await SetAntiforgeryToken(client1);
        
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"api/conversations/{conversationId}/messages/{Guid.Empty}");
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Message");
    }
    
    [Test]
    public async Task DeleteMessage_WhenNotBySender_Returns403() {
        // setup 2 users and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();

        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageDeletedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageDeletedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });

        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);

        var message = await SendMessage(client1, conversationId, body: "Hello world");
        
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"api/conversations/{conversationId}/messages/{message.Id}");
        using var response = await client2.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        Func<Task<MessageDeletedEvent>> task = () => eventReceived.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "DeleteMessage should not broadcast MessageDeleted when delete by non-sender");
    }
    
    [Test]
    public async Task DeleteMessage_Successful_ExecutesExpectedWorkflow() {
        // setup 2 users and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();

        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageDeletedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageDeletedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });
        
        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);

        var message = await SendMessage(client1, conversationId, body: "Hello world");
        
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"api/conversations/{conversationId}/messages/{message.Id}");
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        
        Func<Task<MessageDeletedEvent>> task = () => eventReceived.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "DeleteMessage should broadcast MessageDeleted");

        await using var dbContext = await CreateDbContext();
        
        var messageEntity = await dbContext.Messages
            .Where(c => c.Id == message.Id)
            .Include(m => m.Attachments)
            .SingleAsync();

        messageEntity.DeletedAt.Should().NotBeNull();
    }
}
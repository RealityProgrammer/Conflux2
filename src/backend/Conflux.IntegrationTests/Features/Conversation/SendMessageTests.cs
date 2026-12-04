using Conflux.Application.Dto;
using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Conversation;
using Conflux.WebApi.Notifications.Conversation;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class SendMessageTests : ConversationTestsBase {
    [Test]
    public async Task SendMessage_NoIdempotencyKey_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 1);
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        
        request.Content = content;
                
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoIdempotencyKeyHeader));
    }

    [Test]
    public async Task SendMessage_NoConversation_Returns404() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 1);
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.SendMessageRequest.Body));

        request.Content = content;
        SetIdempotencyKey(request);
                
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Conversation");
    }
    
    [Test]
    public async Task SendMessage_DirectConversationDisallowOutsider_Returns400Or403() {
        // setup 2 users, and friendship between them
        (_, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        var client3 = Factory.CreateClient();
        await QuickSetupUser(client3, 3);
        
        // clients should already have antiforgery tokens at this point
        await SetAntiforgeryToken(client3);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        request.Content = content;
        SetIdempotencyKey(request);
        
        using var response = await client3.SendAsync(request);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendMessage_Successful_ExecutesExpectedWorkflow() {
        // setup 2 users, and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var user1Hub = await CreateHubConnection(client1);
        await using var user2Hub = await CreateHubConnection(client2);
        
        await user1Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        TaskCompletionSource<MessageReceivedEvent> messageReceivedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageReceivedEvent>(nameof(IConfluxClient.MessageReceived), @event => {
            messageReceivedTcs.TrySetResult(@event);
        });
        
        // user 1 send message to the conversation
        // clients should already have antiforgery tokens at this point
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        request.Content = content;
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Data.Should().NotBeNull();
        apiResponse.Data.Body.Should().Be("message body");
        
        Func<Task> task = () => messageReceivedTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "SendMessage should broadcast MessageReceived");
    }
    
    [Test]
    public async Task SendMessage_WithMentioning_PublishMentioningNotification() {
        // setup 2 users, and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var user1Hub = await CreateHubConnection(client1);
        await using var user2Hub = await CreateHubConnection(client2);
        
        await user1Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        TaskCompletionSource<MentioningNotification> mentionTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MentioningNotification>(nameof(IConfluxClient.MessageMentionReceived), @event => {
            mentionTcs.TrySetResult(@event);
        });
        
        // user 1 send message to the conversation
        // clients should already have antiforgery tokens at this point
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent($":u{GetUserId(2)}:"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        request.Content = content;
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        Func<Task> task = () => mentionTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "SendMessage with mentioning should broadcast MessageMentionReceived");
    }
    
    [Test]
    public async Task SendMessage_SelfMentioning_NotPublishMentioningNotification() {
        // setup 2 users, and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var user1Hub = await CreateHubConnection(client1);
        await using var user2Hub = await CreateHubConnection(client2);
        
        await user1Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        TaskCompletionSource<MentioningNotification> mentionTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user1Hub.On<MentioningNotification>(nameof(IConfluxClient.MessageMentionReceived), @event => {
            mentionTcs.TrySetResult(@event);
        });
        
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        // user 1 send message to the conversation
        // clients should already have antiforgery tokens at this point
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent($":u{GetUserId(1)}:"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        request.Content = content;
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        Func<Task> task = () => mentionTcs.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "SendMessage with self-mentioning should not broadcast MessageMentionReceived");
    }

    [Test]
    public async Task SendMessage_MentioningOutsiderOfDirectConversation_NotPublishMentioningNotification() {
        // setup 2 users, and friendship between them
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        var client3 = Factory.CreateClient();
        var testUser3 = await QuickSetupUser(client3, 3);
        
        await using var user3Hub = await CreateHubConnection(client3);
        
        // shouldn't happen but only for testing purpose
        await user3Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        TaskCompletionSource<MentioningNotification> mentionTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user3Hub.On<MentioningNotification>(nameof(IConfluxClient.MessageMentionReceived), @event => {
            mentionTcs.TrySetResult(@event);
        });
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent($":u{testUser3.Id!.Value}:"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        request.Content = content;
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        Func<Task> task = () => mentionTcs.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "SendMessage with mentioning user outside direct conversation should not broadcast MessageMentionReceived");
    }
    
    [Test]
    public async Task SendMessage_UnicodeEmojiNoRestriction_Returns200() {
        // setup 2 users, and friendship between them
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        // user 1 send message to the conversation
        // clients should already have antiforgery tokens at this point
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("\u270C\uFE0F"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        request.Content = content;
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
    
    [Test]
    public async Task SendMessage_UnusableEmoji_Returns400() {
        // setup 2 users, and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var user1Hub = await CreateHubConnection(client1);
        await using var user2Hub = await CreateHubConnection(client2);
        
        await user1Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);

        // user 1 send message to the conversation
        // clients should already have antiforgery tokens at this point
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent($":e{Guid.Empty}:"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        request.Content = content;
        SetIdempotencyKey(request);
        
        using var response = await client1.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var jsonElement = apiResponse.Error.Details.Should().BeOfType<JsonElement>().Which;
        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        var kvp = jsonElement.Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which;

        kvp.Key.Should().Be("body");
        kvp.Value.Should().ContainSingle().Which.Should().Contain("emoji");
    }

    [Test]
    [Arguments("128x128.png")]
    [Arguments("code.cs")]
    [Arguments("Jump.wav")]
    public async Task SendMessage_AllowedAttachmentFormats_UploadsCorrectly(string fileName) {
        // setup 2 users, and friendship between them
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        await using var attachmentStream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Conflux.IntegrationTests.Resources.{fileName}");
        attachmentStream.Should().NotBeNull();
        
        var timelineMessageDto = await SendMessage(client1, conversationId, attachments: new UploadFile[] { new("img.png", attachmentStream) });
        timelineMessageDto.Should().NotBeNull();

        var attachment = timelineMessageDto.Attachments.Should().ContainSingle().Which;
        
        var service = Factory.Services.GetRequiredService<IMessageMediaService>();
        (await service.HasAttachment(attachment.Id)).Should().BeTrue();
    }
}
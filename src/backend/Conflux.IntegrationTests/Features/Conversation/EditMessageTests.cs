using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.TestCommon.Extensions;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Conversation;
using Conflux.WebApi.Notifications.Conversation;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class EditMessageTests : IntegrationTestsBase {
    [Test]
    public async Task EditMessage_NoConversation_Returns404() {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1);
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Conversation");
    }

    [Test]
    public async Task EditMessage_NoMessage_Returns404() {
        // setup 2 users and friendship between them
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await SetAntiforgeryToken(client1);
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{Guid.Empty}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Message");
    }
    
    [Test]
    public async Task EditMessage_WhenNotBySender_Returns403() {
        // setup 2 users and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();

        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageEditedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageEditedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });

        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);

        var message = await SendMessage(client1, conversationId, body: "Hello world");
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client2.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        Func<Task<MessageEditedEvent>> task = () => eventReceived.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "EditMessage should not broadcast MessageEdited when edit by non-sender");
    }
    
    [Test]
    public async Task EditMessage_WithMentioning_NotPublishMentioningNotification() {
        // setup 2 users and friendship between them
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageMentionReceivedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageMentionReceivedEvent>(nameof(IConfluxClient.MessageMentionReceived), @event => {
            eventReceived.TrySetResult(@event);
        });

        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);

        var message = await SendMessage(client1, conversationId, body: "Hello world");
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent($":u{GetUserId(2)}:"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        Func<Task> task = () => eventReceived.Task;
        await task.Should().NotCompleteWithinAsync(3.Seconds(), "EditMessage should not broadcast MessageMentionReceived");
    }

    [Test]
    public async Task EditMessage_ReplaceBody_ExecutesExpectedWorkflow() {
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var user2Hub = BuildHubConnection(client2);

        TaskCompletionSource<MessageEditedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageEditedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });
        
        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);

        var message = await SendMessage(client1, conversationId, body: "initial content");
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("updated content"), nameof(ConversationMessagesController.EditMessageRequest.Body));

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();

        var editedMessageDto = apiResponse.Data;
        editedMessageDto.Should().NotBeNull();

        editedMessageDto.Body.Should().HaveValue().Which.Should().Be("updated content");
        editedMessageDto.Attachments.Should().NotHaveValue();
        
        Func<Task<MessageEditedEvent>> task = () => eventReceived.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "EditMessage should broadcast MessageEdited");

        await using var dbContext = await CreateDbContext();
        
        var messageEntity = await dbContext.Messages
            .Where(c => c.Id == message.Id)
            .Include(m => m.Attachments)
            .SingleAsync();

        messageEntity.Body.Should().Be("updated content");
        messageEntity.Attachments.Should().BeEmpty();
    }
    
    [Test]
    public async Task EditMessage_AddAttachments_ExecutesExpectedWorkflow() {
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageEditedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageEditedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });
        
        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);

        var message = await SendMessage(client1, conversationId, body: "initial content");
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();
        
        using MultipartFormDataContent content = new();
        content.Add(new StreamContent(stream), nameof(ConversationMessagesController.EditMessageRequest.AddAttachments), "image.png");

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();

        var editedMessageDto = apiResponse.Data;
        editedMessageDto.Should().NotBeNull();

        editedMessageDto.Body.Should().NotHaveValue();
        editedMessageDto.Attachments.Should().HaveValue().Which.Should().ContainSingle();
        
        Func<Task<MessageEditedEvent>> task = () => eventReceived.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "EditMessage should broadcast MessageEdited");

        await using var dbContext = await CreateDbContext();
        
        var messageEntity = await dbContext.Messages
            .Where(c => c.Id == message.Id)
            .Include(m => m.Attachments)
            .SingleAsync();

        messageEntity.Body.Should().Be("initial content");
        messageEntity.Attachments.Should().ContainSingle();
        
        var service = Factory.Services.GetRequiredService<IMessageMediaService>();
        (await service.HasAttachment(messageEntity.Attachments[0].Id)).Should().BeTrue();
    }
    
    [Test]
    public async Task EditMessage_RemoveAttachments_ExecutesExpectedWorkflow() {
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();

        await using var user2Hub = BuildHubConnection(client2);
        
        TaskCompletionSource<MessageEditedEvent> eventReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        user2Hub.On<MessageEditedEvent>(nameof(IConfluxClient.MessageEdited), @event => {
            eventReceived.TrySetResult(@event);
        });

        await StartHubConnection(user2Hub, client2);
        await user2Hub.InvokeAsync(nameof(GatewayHub.JoinConversation), conversationId);
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();
        
        var message = await SendMessage(
            client1, 
            conversationId, 
            body: "initial content", 
            attachments: new List<UploadFile> {
                new("image.png", stream),
            }
        );
        
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/conversations/{conversationId}/messages/{message.Id}");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent(message.Attachments!.First().Id.ToString()), nameof(ConversationMessagesController.EditMessageRequest.RemoveAttachmentIds));

        request.Content = content;
                
        using var response = await client1.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<EditedMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();

        var editedMessageDto = apiResponse.Data;
        editedMessageDto.Should().NotBeNull();

        editedMessageDto.Body.Should().NotHaveValue();
        editedMessageDto.Attachments.Should().HaveValue().Which.Should().BeEmpty();
        
        Func<Task<MessageEditedEvent>> task = () => eventReceived.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "EditMessage should broadcast MessageEdited");

        await using var dbContext = await CreateDbContext();
        
        var messageEntity = await dbContext.Messages
            .Where(c => c.Id == message.Id)
            .Include(m => m.Attachments)
            .SingleAsync();

        messageEntity.Body.Should().Be("initial content");
        messageEntity.Attachments.Should().BeEmpty();
        
        var service = Factory.Services.GetRequiredService<IMessageMediaService>();
        (await service.HasAttachment(message.Attachments![0].Id)).Should().BeFalse();
    }
}
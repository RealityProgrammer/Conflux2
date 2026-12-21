using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Conversation;

namespace Conflux.IntegrationTests.Infrastructure;

partial class IntegrationTestsBase {
    protected static async Task<TimelineMessageDto> SendMessage(
        HttpClient client, 
        Guid conversationId, 
        Optional<string> body = default, 
        Optional<IReadOnlyCollection<UploadFile>> attachments = default, 
        string? idempotencyKey = null
    ) {
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
        
        using MultipartFormDataContent content = new();

        if (body.HasValue) {
            content.Add(new StringContent(body.Value), nameof(ConversationMessagesController.SendMessageRequest.Body));
        }

        if (attachments is { HasValue: true, Value: { } attachmentFiles }) {
            foreach (var attachmentFile in attachmentFiles) {
                content.Add(new StreamContent(attachmentFile.Stream), nameof(ConversationMessagesController.SendMessageRequest.Attachments), attachmentFile.FileName);
            }
        }

        request.Content = content;
        SetIdempotencyKey(request, idempotencyKey);
                
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }

    protected static async Task DeleteMessage(HttpClient client, Guid conversationId, Guid messageId) {
        await SetAntiforgeryToken(client);
        
        using var response = await client.DeleteAsync($"api/conversations/{conversationId}/messages/{messageId}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    protected static async Task<TimelineMessageDto> PinMessage(HttpClient client, Guid conversationId, Guid messageId) {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages/{messageId}/pin");
        SetIdempotencyKey(request);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }
}
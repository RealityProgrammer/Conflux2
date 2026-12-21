using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Conversation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conflux.IntegrationTests.Features.Conversation.SendMessage;

public sealed class IdempotencyTests : IntegrationTestsBase {
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);

        services.AddTransient<IStartupFilter, TestResponseDropStartupFilter>();
    }
    
    [Test]
    public async Task SendMessage_MissingIdempotencyKey_ReturnsExpectedResponse() {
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
    public async Task SendMessage_Idempotency_OnlyCreatesOnce() {
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        string idempotencyKey = Guid.NewGuid().ToString();
        
        await SetAntiforgeryToken(client1);

        string messageBody = GetIsolatedName("aeiou");

        await new Func<Task>(async () => {
            using MultipartFormDataContent content = new();
            content.Add(new StringContent(messageBody), nameof(ConversationMessagesController.SendMessageRequest.Body));

            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
            request.Content = content;
            request.Headers.Add(ResponseDropSimulatingMiddleware.HeaderName, "1");
            SetIdempotencyKey(request, idempotencyKey);

            await client1.SendAsync(request);
        }).Should().ThrowAsync<HttpRequestException>();
        
        // resend
        {
            using MultipartFormDataContent content = new();
            content.Add(new StringContent(messageBody), nameof(ConversationMessagesController.SendMessageRequest.Body));

            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{conversationId}/messages");
            request.Content = content;
            SetIdempotencyKey(request, idempotencyKey);
            
            using var response = await client1.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }

        await using var dbContext = await CreateDbContext();

        var messageCount = await dbContext.Messages
            .Where(m => m.Body == messageBody)
            .CountAsync();

        messageCount.Should().Be(1);
    }
}
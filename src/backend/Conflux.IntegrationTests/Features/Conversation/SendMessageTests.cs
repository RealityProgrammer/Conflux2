using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Conversation;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class SendMessageTests : IntegrationTestsBase {
    [Test]
    public async Task SendMessage_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync($"api/conversations/{Guid.Empty}/messages", new object());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
    
    [Test]
    public async Task SendMessage_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();
        
        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync($"api/conversations/{Guid.Empty}/messages", new object());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendMessage_NoInitialProfileAccount_Returns403() {
        var client = Factory.CreateClient();
        
        await CreateAndAuthenticateUser(client, 1);
        await ConfirmUserEmail(client, 1);

        using var response = await client.PostAsJsonAsync($"api/conversations/{Guid.Empty}/messages", new object());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendMessage_NoAntiforgeryToken_Returns400() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        
        request.Content = content;
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
    
    [Test]
    public async Task SendMessage_NoIdempotencyKey_Returns400() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        using var csrfResponse = await RequestAntiforgeryToken(client);
        
        var container = GetCookieContainer(client);
        var csrfCookie = container.GetCookies(client.BaseAddress!)["XSRF-TOKEN"];
        csrfCookie.Should().NotBeNull();
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.SendMessageRequest.Body));
        
        request.Content = content;
        request.Headers.Add("X-CSRF-TOKEN", csrfCookie.Value);
        
        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoIdempotencyKeyHeader));
    }

    [Test]
    public async Task SendMessage_NoConversation_Returns404() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        using var csrfResponse = await RequestAntiforgeryToken(client);
        
        var container = GetCookieContainer(client);
        var csrfCookie = container.GetCookies(client.BaseAddress!)["XSRF-TOKEN"];
        csrfCookie.Should().NotBeNull();
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages");
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("message body"), nameof(ConversationMessagesController.SendMessageRequest.Body));

        request.Content = content;
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.Add("X-CSRF-TOKEN", csrfCookie.Value);
        
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>();
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Conversation");
    }
}
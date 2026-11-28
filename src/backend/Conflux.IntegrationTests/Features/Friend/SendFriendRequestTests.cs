using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;

namespace Conflux.IntegrationTests.Features.Friend;

public sealed class SendFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task SendFriendRequest_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync($"api/friend-requests", new object());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
    
    [Test]
    public async Task SendFriendRequest_NoAntiforgeryToken_Returns401() {
        var client = Factory.CreateClient();
        
        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/friend-requests", new object());

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<SendFriendRequestResult>>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
    
    [Test]
    public async Task SendFriendRequest_UserUnverifiedEmail_Returns403() {
        var client = Factory.CreateClient();
        
        await CreateAndAuthenticateUser(client, 1);
        using var csrfResponse = await RequestAntiforgeryToken(client);
        
        var container = GetCookieContainer(client);
        var csrfCookie = container.GetCookies(client.BaseAddress!)["XSRF-TOKEN"];
        csrfCookie.Should().NotBeNull();
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");

        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(Guid.Empty));
        request.Headers.Add("X-CSRF-TOKEN", csrfCookie.Value);

        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
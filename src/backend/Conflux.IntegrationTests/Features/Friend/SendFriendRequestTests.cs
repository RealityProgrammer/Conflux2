using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Conflux.IntegrationTests.Features.Friend;

public sealed class SendFriendRequestTests : IntegrationTestsBase {
    [Test]
    public async Task SendFriendRequest_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task SendFriendRequest_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendFriendRequest_NoInitialProfile_Returns403() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        await LoginUser(client, 1);
        
        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendFriendRequest_NoAntiforgeryToken_Returns401() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1, "TestUser");

        using var response = await client.PostAsync("api/friend-requests", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<SendFriendRequestResult>>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
    
    [Test]
    public async Task SendFriendRequest_NoRecipient_Returns404() {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1, "TestUser");
        
        using var csrfResponse = await RequestAntiforgeryToken(client);
        
        var container = GetCookieContainer(client);
        var csrfCookie = container.GetCookies(client.BaseAddress!)["XSRF-TOKEN"];
        csrfCookie.Should().NotBeNull();

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(Guid.Empty));
        request.Headers.Add("X-CSRF-TOKEN", csrfCookie.Value);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("User");
    }
    
    [Test]
    public async Task SendFriendRequest_Successful_Returns200AndRecordFriendRequest() {
        var client = Factory.CreateClient();

        var testUser1 = await QuickSetupUser(client, 1, "TestUser1");
        var testUser2 = await QuickSetupUser(client, 2, "TestUser2");
        
        using var csrfResponse = await RequestAntiforgeryToken(client);
        
        var container = GetCookieContainer(client);
        var csrfCookie = container.GetCookies(client.BaseAddress!)["XSRF-TOKEN"];
        csrfCookie.Should().NotBeNull();

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(testUser1.Id!.Value));
        request.Headers.Add("X-CSRF-TOKEN", csrfCookie.Value);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
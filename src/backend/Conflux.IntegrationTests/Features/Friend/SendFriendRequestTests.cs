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

        using var response = await client.PostAsJsonAsync("api/friend-requests", new object());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task SendFriendRequest_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/friend-requests", new object());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendFriendRequest_NoInitialProfileAccount_Returns403() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        await LoginUser(client, 1);
        
        using var response = await client.PostAsJsonAsync("api/friend-requests", new object());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SendFriendRequest_NoAntiforgeryToken_Returns401() {
        var client = Factory.CreateClient();
        
        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");

        using var response = await client.PostAsJsonAsync("api/friend-requests", new object());

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<SendFriendRequestResult>>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
}
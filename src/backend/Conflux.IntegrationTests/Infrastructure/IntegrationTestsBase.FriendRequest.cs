using Conflux.Application.Dto;
using Conflux.Domain.Enums;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;

namespace Conflux.IntegrationTests.Infrastructure;

partial class IntegrationTestsBase {
    protected static async Task<Guid> SendFriendRequest(HttpClient client, Guid recipientId) {
        await SetAntiforgeryToken(client);
            
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(recipientId));

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
            
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<SendFriendRequestResult>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();
        apiResponse.Data.RelationshipStatus.Should().Be(UserRelationshipStatus.OutcomingRequest);

        Guid requestId = apiResponse.Data.FriendRequestId;

        return requestId;
    }

    protected static async Task CancelFriendRequest(HttpClient client, Guid requestId) {
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
            
        using var response = await client.SendAsync(request);
            
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
    
    protected static async Task RejectFriendRequest(HttpClient client, Guid requestId) {
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
            
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected static async Task AcceptFriendRequest(HttpClient client, Guid requestId) {
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
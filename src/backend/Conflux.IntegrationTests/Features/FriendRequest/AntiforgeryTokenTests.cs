using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;

namespace Conflux.IntegrationTests.Features.FriendRequest;

public sealed class AntiforgeryTokenTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Post, "api/friend-requests");
        yield return () => (HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/cancel");
        yield return () => (HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/reject");
        yield return () => (HttpMethod.Post, $"api/friend-requests/{Guid.Empty}/accept");
    }
    
    [Test]
    [MethodDataSource(typeof(AntiforgeryTokenTests), nameof(MethodAndUrlArguments))]
    public async Task FriendRequestEndpoints_MissingAntiforgeryToken_Returns401(HttpMethod method, string url) {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1);
        RemoveAntiforgeryToken(client);

        using var request = new HttpRequestMessage(method, url);
        SetIdempotencyKey(request);
        
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
}
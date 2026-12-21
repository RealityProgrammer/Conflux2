using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class AntiforgeryTokenTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Post, "api/communities");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}");
        
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/channels");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/channels/{Guid.Empty}");
        
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/channel-categories");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/channel-categories/{Guid.Empty}");
        
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/roles");
        yield return () => (HttpMethod.Patch, $"api/communities/{Guid.Empty}/roles/{Guid.Empty}");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/roles/{Guid.Empty}");
        
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/emojis");
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/emojis/delete");
        
        yield return () => (HttpMethod.Patch, $"api/communities/{Guid.Empty}/members/{Guid.Empty}/roles");
        
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/channel-categories");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/channel-categories/{Guid.Empty}");
        
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/channels");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/channels/{Guid.Empty}");
    }
    
    [Test]
    [MethodDataSource(typeof(AntiforgeryTokenTests), nameof(MethodAndUrlArguments))]
    public async Task ServerEndpoints_MissingAntiforgeryToken_Returns401(HttpMethod method, string url) {
        var clients = await QuickSetupUserClients(0);
        RemoveAntiforgeryToken(clients);
        
        using var request = new HttpRequestMessage(method, url);
        SetIdempotencyKey(request);
        
        using var response = await clients[0].SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
}
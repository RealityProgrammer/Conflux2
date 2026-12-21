using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class AntiforgeryTokenTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages");
        yield return () => (HttpMethod.Patch, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}");
        yield return () => (HttpMethod.Delete, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}/pin");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}/unpin");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}/reactions");
    }
    
    [Test]
    [MethodDataSource(typeof(AntiforgeryTokenTests), nameof(MethodAndUrlArguments))]
    public async Task ConversationMessageEndpoints_MissingAntiforgeryToken_Returns401(HttpMethod method, string url) {
        var client = Factory.CreateClient();
        
        await QuickSetupUser(client, 1);
        RemoveAntiforgeryToken(client);

        using var request = new HttpRequestMessage(method, url);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
}
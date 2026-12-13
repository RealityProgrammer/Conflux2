using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class AccessTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Get, $"api/conversations/{Guid.Empty}/messages");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/search");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages");
        yield return () => (HttpMethod.Patch, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}");
        yield return () => (HttpMethod.Delete, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}/pin");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}/unpin");
        yield return () => (HttpMethod.Post, $"api/conversations/{Guid.Empty}/messages/{Guid.Empty}/reactions");
    }
    
    [Test]
    [MethodDataSource(typeof(AccessTests), nameof(MethodAndUrlArguments))]
    public async Task ConversationMessageEndpoints_Unauthorized_Returns401(HttpMethod method, string url) {
        var client = Factory.CreateClient();
        
        using var request = new HttpRequestMessage(method, url);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
    
    [Test]
    [MethodDataSource(typeof(AccessTests), nameof(MethodAndUrlArguments))]
    public async Task ConversationMessageEndpoints_UnverifiedAccount_Returns403(HttpMethod method, string url) {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        await SetAntiforgeryToken(client);
        using var request = new HttpRequestMessage(method, url);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    [MethodDataSource(typeof(AccessTests), nameof(MethodAndUrlArguments))]
    public async Task ConversationMessageEndpoints_NoInitialProfile_Returns403(HttpMethod method, string url) {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        await LoginUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(method, url);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
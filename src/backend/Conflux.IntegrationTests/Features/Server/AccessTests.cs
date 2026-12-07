using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class AccessTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Post, "api/invitations");
        yield return () => (HttpMethod.Post, "api/invitations/AAA/join");
        yield return () => (HttpMethod.Post, "api/communities");
        yield return () => (HttpMethod.Get, $"api/communities/{Guid.Empty}/details");
        yield return () => (HttpMethod.Get, $"api/communities/{Guid.Empty}/details/channel-categories");
        yield return () => (HttpMethod.Get, $"api/communities/{Guid.Empty}/details/authorize");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}");
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/channel-categories");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/channel-categories/{Guid.Empty}");
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/channels");
        yield return () => (HttpMethod.Get, $"api/communities/{Guid.Empty}/channels/{Guid.Empty}");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/channels/{Guid.Empty}");
        yield return () => (HttpMethod.Post, $"api/communities/{Guid.Empty}/roles");
        yield return () => (HttpMethod.Patch, $"api/communities/{Guid.Empty}/roles/{Guid.Empty}");
        yield return () => (HttpMethod.Delete, $"api/communities/{Guid.Empty}/roles/{Guid.Empty}");
        yield return () => (HttpMethod.Patch, $"api/communities/{Guid.Empty}/members/{Guid.Empty}/roles");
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
        
        using var request = new HttpRequestMessage(method, url);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
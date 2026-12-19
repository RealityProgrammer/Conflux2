using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.User;

public sealed class AccessTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Post, "api/users/me/names");
        yield return () => (HttpMethod.Patch, "api/users/me/profile");
    }

    [Test]
    [MethodDataSource(typeof(AccessTests), nameof(MethodAndUrlArguments))]
    public async Task UserEndpoints_Unauthorized_Returns401(HttpMethod method, string url) {
        var client = Factory.CreateClient();
        
        using var request = new HttpRequestMessage(method, url);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
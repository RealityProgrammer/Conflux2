using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.Identity;

public sealed class AccessTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Post, "api/auth/logout");
        yield return () => (HttpMethod.Post, "api/auth/logout-all");
        yield return () => (HttpMethod.Post, "api/auth/refresh");
        yield return () => (HttpMethod.Post, "api/auth/delete-account");
        yield return () => (HttpMethod.Post, "api/auth/restore-account");
        yield return () => (HttpMethod.Get, "api/auth/authorization-info");
        yield return () => (HttpMethod.Post, "api/auth/resend-confirm-email");
        yield return () => (HttpMethod.Post, "api/auth/change-password");
        yield return () => (HttpMethod.Get, "api/auth/sessions");
        yield return () => (HttpMethod.Delete, $"api/auth/sessions/{Guid.Empty}");
        yield return () => (HttpMethod.Delete, "api/auth/sessions/others");
    }

    [Test]
    [MethodDataSource(typeof(AccessTests), nameof(MethodAndUrlArguments))]
    public async Task IdentityEndpoints_Unauthorized_Returns401(HttpMethod method, string url) {
        var client = Factory.CreateClient();
        
        using var request = new HttpRequestMessage(method, url);

        if (method.Method == "POST") {
            request.Content = JsonContent.Create(new { }, options: DefaultSerializerOptions);
        }
        
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
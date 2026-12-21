using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;

namespace Conflux.IntegrationTests.Features.Identity;

public sealed class AntiforgeryTokenTests : IntegrationTestsBase {
    public static IEnumerable<Func<(HttpMethod Method, string Url)>> MethodAndUrlArguments() {
        yield return () => (HttpMethod.Post, "api/auth/delete-account");
        yield return () => (HttpMethod.Post, "api/auth/restore-account");
        yield return () => (HttpMethod.Post, "api/auth/forgot-password");
    }
    
    [Test]
    [MethodDataSource(typeof(AntiforgeryTokenTests), nameof(MethodAndUrlArguments))]
    public async Task IdentityEndpoints_MissingAntiforgeryToken_Returns401(HttpMethod method, string url) {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        RemoveAntiforgeryToken(client);
    
        using var request = new HttpRequestMessage(method, url);
        using var response = await client.SendAsync(request);
    
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.AntiforgeryTokenVerificationFailed));
    }
}
using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.Identity;

public class LogoutEndpointTests : IntegrationTestsBase {
    [Test]
    public async Task Logout_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsync("api/auth/logout", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Logout_Authorized_Succeeds() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var healthcheckResponse1 = await client.GetAsync("api/auth-healthcheck");
        healthcheckResponse1.StatusCode.Should().Be(HttpStatusCode.OK);

        using var logoutResponse = await client.PostAsync("api/auth/logout", null);
        logoutResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var healthcheckResponse2 = await client.GetAsync("api/auth-healthcheck");
        healthcheckResponse2.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

using System.Net;
using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Identity;

public class LogoutEndpointTests : IntegrationTestsBase {
    [Test]
    public async Task Logout_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        var response = await client.PostAsync("api/auth/logout", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Logout_Authorized_Succeeds() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        var response = await client.GetAsync("api/auth-healthcheck");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        response = await client.PostAsync("api/auth/logout", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        response = await client.GetAsync("api/auth-healthcheck");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

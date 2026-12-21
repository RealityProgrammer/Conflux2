using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.Identity;

public class LogoutTests : IntegrationTestsBase {
    [Test]
    public async Task Logout_Authorized_Succeeds() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var logoutResponse = await client.PostAsync("api/auth/logout", null);
        logoutResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var healthcheckResponse = await client.GetAsync("api/auth-healthcheck");
        healthcheckResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

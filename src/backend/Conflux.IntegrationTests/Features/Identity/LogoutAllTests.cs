using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.Identity;

public sealed class LogoutAllTests : IntegrationTestsBase {
    [Test]
    public async Task LogoutAll_Authorized_Succeeds() {
        var clients = await QuickSetupUserClients(0, 0, 0);

        using var logoutResponse = await clients[0].PostAsync("api/auth/logout-all", null);
        logoutResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var healthcheckResponse1 = await clients[0].GetAsync("api/auth-healthcheck");
        healthcheckResponse1.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        
        using var healthcheckResponse2 = await clients[1].GetAsync("api/auth-healthcheck");
        healthcheckResponse2.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        
        using var healthcheckResponse3 = await clients[2].GetAsync("api/auth-healthcheck");
        healthcheckResponse3.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
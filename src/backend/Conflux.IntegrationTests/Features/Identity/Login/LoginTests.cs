using Conflux.IntegrationTests.Infrastructure;

namespace Conflux.IntegrationTests.Features.Identity.Login;

public class LoginTests : IntegrationTestsBase {
    [Test]
    public async Task Login_InvalidCredentials_Returns400() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync("api/auth/login", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Password1!",
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Login_Successfully_Returns200() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var healthcheck = await client.GetAsync("api/auth-healthcheck");
        healthcheck.StatusCode.Should().Be(HttpStatusCode.OK);
    }
    
    [Test]
    public async Task Login_AccessTokenExpired_ReturnsExpectedResponse() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        FakeTimeProvider.Advance(TimeSpan.FromHours(3));
        
        using var authHealthcheck = await client.GetAsync("api/auth-healthcheck");
        authHealthcheck.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

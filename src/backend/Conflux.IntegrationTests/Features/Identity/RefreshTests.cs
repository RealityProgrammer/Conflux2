using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;

namespace Conflux.IntegrationTests.Features.Identity;

public sealed class RefreshTests : IntegrationTestsBase {
    [Test]
    public async Task Refresh_InstantSuccessfully_ReturnsExpectedResponse() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);

        using var response = await client.PostAsync("api/auth/refresh", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<AuthenticateController.RefreshResponse>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        using var authHealthcheck = await client.GetAsync("api/auth-healthcheck");
        authHealthcheck.StatusCode.Should().Be(HttpStatusCode.OK);
    }
    
    [Test]
    public async Task Refresh_PastTokenDuration_ReturnsExpectedResponse() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);

        using var response = await client.PostAsync("api/auth/refresh", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<AuthenticateController.RefreshResponse>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();
        
        FakeTimeProvider.Advance(TimeSpan.FromHours(3));

        using var authHealthcheck = await client.GetAsync("api/auth-healthcheck");
        authHealthcheck.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Refresh_WhenExpired_ReturnsExpectedResponse() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        FakeTimeProvider.Advance(TimeSpan.FromHours(3));
        
        using var response = await client.PostAsync("api/auth/refresh", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        using var authHealthcheck = await client.GetAsync("api/auth-healthcheck");
        authHealthcheck.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
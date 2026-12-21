using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.IdentityModel.Tokens;
using TUnit.Core.Logging;

namespace Conflux.IntegrationTests.Features.Identity.ResetPassword;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task ResetPassword_Successfully_ExecutesExpectedWorkflow() {
        // setup
        var client = Factory.CreateClient();
        (string email, string oldPassword, _) = await QuickSetupUser(client, 0);

        await SetAntiforgeryToken(client);
        
        var token = await ForgotPassword(client, email);
        token.Should().NotBeNullOrEmpty();

        // act
        string newPassword = $"ResetPassword_{Guid.NewGuid().ToString()}";
        
        using var response = await client.PostAsJsonAsync(
            "/api/auth/reset-password", 
            new AuthenticateController.ResetPasswordRequest(email, Base64UrlEncoder.Encode(token), newPassword)
        );
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // test password has been updated
        await Logout(client);
        
        // failure login
        using var loginResponse1 = await client.PostAsJsonAsync(
            "api/auth/login", 
            new AuthenticateController.LoginRequest(email, oldPassword), 
            DefaultSerializerOptions
        );

        loginResponse1.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await loginResponse1.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.InvalidCredentials));
        
        // successful login
        using var loginResponse2 = await client.PostAsJsonAsync(
            "api/auth/login", 
            new AuthenticateController.LoginRequest(email, newPassword), 
            DefaultSerializerOptions
        );

        loginResponse2.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
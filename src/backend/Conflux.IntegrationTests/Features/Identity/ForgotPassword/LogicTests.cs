using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi.Controllers;
using NSubstitute;

namespace Conflux.IntegrationTests.Features.Identity.ForgotPassword;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task ForgotPassword_RandomEmail_Returns200AndNotInvokeSendEmail() {
        var client = Factory.CreateClient();
        await SetAntiforgeryToken(client);

        var email = $"{GetIsolatedName("rand")}@integration_test.com";
        
        using var response = await client.PostAsJsonAsync(
            "api/auth/forgot-password", 
            new AuthenticateController.ForgotPasswordRequest(email),
            DefaultSerializerOptions
        );
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        await GlobalFactory.AuthMailServiceMock
            .DidNotReceive()
            .SendConfirmationEmail(email, Arg.Any<string>());
    }
    
    [Test]
    public async Task ForgotPassword_ExistingEmail_Returns200AndInvokesSendEmail() {
        var client = Factory.CreateClient();
        var testUser = await QuickSetupUser(client, 0);
        
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsJsonAsync(
            "api/auth/forgot-password", 
            new AuthenticateController.ForgotPasswordRequest(testUser.Email),
            DefaultSerializerOptions
        );
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        await GlobalFactory.AuthMailServiceMock
            .Received()
            .SendConfirmationEmail(testUser.Email, Arg.Any<string>());
    }
}
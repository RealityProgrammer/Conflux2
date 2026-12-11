using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Conflux.IntegrationTests.Features.Identity;

public sealed class EmailConfirmationTests : IntegrationTestsBase {
    [Test]
    public async Task ConfirmEmail_Unauthorized_AllowThrough() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "api/auth/confirm-email", 
            new AuthenticateController.ConfirmEmailRequest("", ""), 
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ConfirmEmail_NonExistingEmail_Returns400AndInvalidCredentialsError() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "api/auth/confirm-email", 
            new AuthenticateController.ConfirmEmailRequest("a@e", ""), 
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.InvalidCredentials));
    }
    
    [Test]
    public async Task ConfirmEmail_IncorrectConfirmationCode_Returns400AndInvalidCredentialsError() {
        var client = Factory.CreateClient();

        var user = await CreateUser(client, 1);

        using var response = await client.PostAsJsonAsync(
            "api/auth/confirm-email", 
            new AuthenticateController.ConfirmEmailRequest(user.Email, ""), 
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.InvalidCredentials));
    }

    [Test]
    public async Task ConfirmEmail_Successfully_Returns200AndUpdateDatabase() {
        var client = Factory.CreateClient();

        var user = await CreateUser(client, 1);
        
        var token = GlobalFactory.AuthMailServiceMock
            .ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAuthMailService.SendConfirmationEmail))
            .Where(c => c.GetArguments()[0] as string == user.Email)
            .Select(c => (string)c.GetArguments()[1]!)
            .Should()
            .ContainSingle()
            .Which;

        using var response = await client.PostAsJsonAsync(
            "api/auth/confirm-email", 
            new AuthenticateController.ConfirmEmailRequest(user.Email, Base64UrlEncoder.Encode(token)), 
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateDbContext();

        var userEntity = await dbContext.Users
            .Where(u => u.Email == user.Email)
            .SingleAsync();

        userEntity.EmailConfirmed.Should().BeTrue();
    }
    
    [Test]
    public async Task ConfirmEmail_AlreadyConfirmed_Returns200() {
        var client = Factory.CreateClient();

        var user = await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        
        var token = GlobalFactory.AuthMailServiceMock
            .ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAuthMailService.SendConfirmationEmail))
            .Where(c => c.GetArguments()[0] as string == user.Email)
            .Select(c => (string)c.GetArguments()[1]!)
            .Should()
            .ContainSingle()
            .Which;

        using var response = await client.PostAsJsonAsync(
            "api/auth/confirm-email", 
            new AuthenticateController.ConfirmEmailRequest(user.Email, Base64UrlEncoder.Encode(token)), 
            DefaultSerializerOptions
        );
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task ResendConfirmEmail_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsync( "api/auth/resend-confirm-email", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ResendConfirmEmail_Successful_Returns200AndInvokesRemailSend() {
        var client = Factory.CreateClient();

        var user = await CreateAndAuthenticateUser(client, 1);
        
        using var response = await client.PostAsync( "api/auth/resend-confirm-email", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        GlobalFactory.AuthMailServiceMock
            .ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAuthMailService.SendConfirmationEmail))
            .Should()
            .Contain(c => c.GetArguments()[0] as string == user.Email);
    }
    
    [Test]
    public async Task ResendConfirmEmail_UserAlreadyConfirmed_Returns403() {
        var client = Factory.CreateClient();

        var user = await CreateAndAuthenticateUser(client, 1);
        await VerifyUserAccount(client, 1);
        
        using var response = await client.PostAsync( "api/auth/resend-confirm-email", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
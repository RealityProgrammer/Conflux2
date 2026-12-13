using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using NSubstitute;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity;

public class RegisterTests : IntegrationTestsBase {
    [Test]
    public async Task Register_MissingEmail_Returns400() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync("api/auth/register", new {
            password = "Password1!",
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("email");
    }

    [Test]
    public async Task Register_MissingPassword_Returns400() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("password");
    }

    [Test]
    public async Task Register_PasswordInsufficientLength_Returns400() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Abc123!",   // 7 characters
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("password");
    }

    [Test]
    public async Task Register_PasswordMissingNumerical_Returns400() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Abcdefgh!",
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("password");
    }

    [Test]
    public async Task Register_PasswordMissingSpecialCharacter_Returns400() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Abcdefgh123",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("password");
    }

    [Test]
    public async Task Register_PasswordMissingUppercase_Returns400() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "abcdefgh123!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("password");
    }
    
    [Test]
    public async Task Register_DuplicateEmail_Returns400() {
        var client = Factory.CreateClient();

        var email = $"{GetIsolatedName("user")}@example.com";

        using var response1 = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password = "Password1!",
        });

        response1.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response2 = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password = "Password1!",
        });

        // general BadRequest instead of Conflicted
        response2.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Register_Successful_Returns201() {
        var client = Factory.CreateClient();

        var user = await CreateUser(client, 1);

        var sendConfirmationEmailCalls = GlobalFactory.AuthMailServiceMock
            .ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IAuthMailService.SendConfirmationEmail));
            
        sendConfirmationEmailCalls
            .Should()
            .Contain(c => c.GetArguments()[0] as string == user.Email);
    }
}

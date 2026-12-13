using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity;

public class ChangePasswordTests : IntegrationTestsBase {
    [Test]
    public async Task ChangePassword_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
            newPassword = "Password2!",
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ChangePassword_MissingOldPassword_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            newPassword = "Password2!",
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
            .Which.Key.Should().Be("oldPassword");
    }

    [Test]
    public async Task ChangePassword_MissingNewPassword_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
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
            .Which.Key.Should().Be("newPassword");
    }

    [Test]
    public async Task ChangePassword_IncorrectOldPassword_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "abcdef123456",
            newPassword = "Password2!",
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
            .Which.Key.Should().Be("oldPassword");
    }

    [Test]
    public async Task ChangePassword_PasswordInsufficientLength_Returns400() {
        var client = Factory.CreateClient();

        var user = await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = user.Password,
            newPassword = "Abc123!",    // 7 characters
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
            .Which.Key.Should().Be("newPassword");
    }

    [Test]
    public async Task ChangePassword_PasswordMissingNumerical_Returns400() {
        var client = Factory.CreateClient();

        var user = await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = user.Password,
            newPassword = "Abcdefgh!",
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement.Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("newPassword");
    }

    [Test]
    public async Task ChangePassword_PasswordMissingSpecialCharacter_Returns400() {
        var client = Factory.CreateClient();

        var user = await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = user.Password,
            newPassword = "Abcd1234",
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
            .Which.Key.Should().Be("newPassword");
    }

    [Test]
    public async Task ChangePassword_PasswordMissingUppercase_Returns400() {
        var client = Factory.CreateClient();

        var user = await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = user.Password,
            newPassword = "abcd1234!",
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
            .Which.Key.Should().Be("newPassword");
    }

    [Test]
    public async Task ChangePassword_AndLoginWithNewPassword_Succeeds() {
        var client = Factory.CreateClient();
    
        var testUser = await CreateAndAuthenticateUser(client, 1);
    
        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = testUser.Password,
            newPassword = "Password2!",
        }, DefaultSerializerOptions);
    
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    
        UpdateUserPassword(1, "Password2!");
        
        using var loginResponse = await TryLoginUser(client, 1, "Password2!");
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

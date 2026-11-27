using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity;

public class ChangePasswordEndpointTests : IntegrationTestsBase {
    [Test]
    public async Task ChangePassword_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        await CreateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
            newPassword = "Password2!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ChangePassword_MissingOldPassword_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            newPassword = "Password2!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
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

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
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

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "abcdef123456",
            newPassword = "Password2!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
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

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
            newPassword = "Abc123!",    // 7 characters
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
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

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
            newPassword = "Abcdefgh!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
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
    public async Task ChangePassword_PasswordMissingSpecialCharacter_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
            newPassword = "Abcd1234",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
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

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
            newPassword = "abcd1234!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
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
        var email = $"{GetIsolatedName("user")}@example.com";

        await CreateAndAuthenticateUser(client, email, "Password1!");

        using var response = await client.PostAsJsonAsync("api/auth/change-password", new {
            oldPassword = "Password1!",
            newPassword = "Password2!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await LoginUser(client, email, "Password2!");
    }
}

using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity.ResetPassword;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task ResetPassword_MissingEmail_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/reset-password", new {
            token = "Abc",
            password = "Password2!",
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
    public async Task ResetPassword_MissingToken_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/reset-password", new {
            email = "a@e",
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
            .Which.Key.Should().Be("token");
    }
    
    [Test]
    public async Task ResetPassword_MissingPassword_Returns400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync("api/auth/reset-password", new {
            email = "a@e",
            token = "token",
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
}
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity.ForgotPassword;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task ForgotPassword_MissingEmail_Returns400() {
        var client = Factory.CreateClient();

        await SetAntiforgeryToken(client);

        using var response = await client.PostAsJsonAsync("api/auth/forgot-password", new object());
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var jsonElement = apiResponse.Error.Details.Should().BeOfType<JsonElement>().Which;
        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement.Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("email");
    }
}
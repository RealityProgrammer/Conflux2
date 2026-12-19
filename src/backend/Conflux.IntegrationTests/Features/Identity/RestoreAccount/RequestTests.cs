using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity.RestoreAccount;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task RestoreAccount_MissingRestorationPassword_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        await DeleteAccount(client, new(UserAccountDeleteReason.Bugs, "Message", Guid.NewGuid().ToString()));

        await LoginUser(client, 0);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/restore-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new { }, options: DefaultSerializerOptions);

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("restorationPassword");
    }
}
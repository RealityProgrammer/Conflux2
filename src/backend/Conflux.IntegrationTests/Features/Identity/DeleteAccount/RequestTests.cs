using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity.DeleteAccount;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task DeleteAccount_MissingReason_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        await SetAntiforgeryToken(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            extraMessage = "Message",
            restorationPassword = Guid.NewGuid().ToString(),
        }, options: DefaultSerializerOptions);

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
            .Which.Key.Should().Be("reason");
    }
    
    [Test]
    public async Task DeleteAccount_MissingExtraMessage_NotReturns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            reason = UserAccountDeleteReason.Bugs,
            restorationPassword = Guid.NewGuid().ToString(),
        }, options: DefaultSerializerOptions);

        using var response = await client.SendAsync(request);
        
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task DeleteAccount_MissingRestorationPassword_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            reason = UserAccountDeleteReason.Bugs,
            extraMessage = "Message",
        }, options: DefaultSerializerOptions);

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
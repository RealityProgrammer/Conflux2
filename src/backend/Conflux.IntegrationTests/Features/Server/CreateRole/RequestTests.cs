using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Server.CreateRole;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task CreateRole_MissingName_Returns400() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverDto.Id}/roles");
        request.Content = JsonContent.Create(new { });
        SetIdempotencyKey(request);
        
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("name");
    }
}
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using System.Reflection;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Server.CreateServer;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task CreateServer_MissingName_Returns400() {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1);
        await SetAntiforgeryToken(client);
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/communities");
        SetIdempotencyKey(request);
        
        using MultipartFormDataContent content = new();
        content.Add(new StreamContent(stream), nameof(ServerController.CreateServerRequest.Avatar));

        request.Content = content;
        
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
            .Which.Key.Should().Be("name");
    }
    
    [Test]
    public async Task CreateServer_MissingAvatar_Returns200() {
        var client = Factory.CreateClient();

        await QuickSetupUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/communities");
        SetIdempotencyKey(request);
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("TestServer"), nameof(ServerController.CreateServerRequest.Name));

        request.Content = content;
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
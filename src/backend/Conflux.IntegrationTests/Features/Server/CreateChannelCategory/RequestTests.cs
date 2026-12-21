using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Server.CreateChannelCategory;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task CreateChannelCategory_MissingName_Returns400() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        var serverDto = await CreateServer(client, "TestServer");
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channel-categories");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new { }, options: DefaultSerializerOptions);
        
        var response = await client.SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        var kvp = jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which;
            
        kvp.Key.Should().Be("name");
    }
}
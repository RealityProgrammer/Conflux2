using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Server.CreateChannel;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task CreateChannel_MissingName_Returns400() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        var serverDto = await CreateServer(client, "TestServer");
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channels");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            type = ChannelType.Text,
            categoryId = (Guid?)null,
        }, options: DefaultSerializerOptions);
        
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
    
    [Test]
    public async Task CreateChannel_MissingType_Returns400() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        var serverDto = await CreateServer(client, "TestServer");
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channels");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            name = "Channel0",
            categoryId = (Guid?)null,
        }, options: DefaultSerializerOptions);
        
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
            
        kvp.Key.Should().Be("type");
    }
    
    [Test]
    public async Task CreateChannel_MissingCategoryId_NotReturns400() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        var serverDto = await CreateServer(client, "TestServer");
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channels");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            name = "Channel0",
            type = ChannelType.Text,
        }, options: DefaultSerializerOptions);
        
        var response = await client.SendAsync(request);
        
        // assert
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }
}
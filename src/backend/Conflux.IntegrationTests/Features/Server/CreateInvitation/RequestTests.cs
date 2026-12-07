using Conflux.Application.Enums;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Server.CreateInvitation;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task CreateInvitation_MissingServerId_Returns400() {
        (var clients, _) = await QuickSetupServerScenario(1, 0, "TestServer");

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            maxUses = 1,
            expireAfter = InvitationExpireAfter.FifteenMinutes,
        });
        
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
            .Which.Key.Should().Be("serverId");
    }
    
    [Test]
    public async Task CreateInvitation_MissingMaxUses_Returns200() {
        (var clients, var serverDto) = await QuickSetupServerScenario(1, 0, "TestServer");

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            serverId = serverDto.Id,
            expireAfter = InvitationExpireAfter.FifteenMinutes,
        });
        
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
    
    [Test]
    public async Task CreateInvitation_NullMaxUses_Returns200() {
        (var clients, var serverDto) = await QuickSetupServerScenario(1, 0, "TestServer");

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            serverId = serverDto.Id,
            maxUses = (int?)null,
            expireAfter = InvitationExpireAfter.FifteenMinutes,
        });
        
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
    
    [Test]
    public async Task CreateInvitation_MissingExpireAfter_Returns200() {
        (var clients, var serverDto) = await QuickSetupServerScenario(1, 0, "TestServer");

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            serverId = serverDto.Id,
            maxUses = 1,
        });
        
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
    
    [Test]
    public async Task CreateInvitation_UndefinedExpireAfter_Returns400() {
        (var clients, var serverDto) = await QuickSetupServerScenario(1, 0, "TestServer");

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new {
            serverId = serverDto.Id,
            maxUses = 1,
            expireAfter = (InvitationExpireAfter)int.MaxValue,
        });
        
        using var response = await clients[0].SendAsync(request);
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
            
        kvp.Key.Should().Be("expireAfter");
        kvp.Value.Should().ContainSingle().Which.Should().Contain("enum");
    }
}
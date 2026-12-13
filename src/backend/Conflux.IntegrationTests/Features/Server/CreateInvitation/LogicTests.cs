using Conflux.Application.Enums;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;

namespace Conflux.IntegrationTests.Features.Server.CreateInvitation;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task CreateInvitation_NoServer_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new InvitationController.CreateInvitationRequest(
            Guid.Empty,
            1,
            InvitationExpireAfter.FiveMinutes
        ), options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Server");
    }
    
    [Test]
    public async Task CreateInvitation_Successful_ReturnsExpectedResponse() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new InvitationController.CreateInvitationRequest(
            serverDto.Id,
            1,
            InvitationExpireAfter.FiveMinutes
        ), options: DefaultSerializerOptions);
        
        using var response = await clients[0].SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<string>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();
    }

    [Test]
    public async Task CreateInvitation_MultipleInfiniteInvitation_ReturnsSameInvitation() {
        var clients = await QuickSetupUserClients(0);
        var serverDto = await CreateServer(clients[0]);

        using var request1 = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request1);
        request1.Content = JsonContent.Create(new {
            serverId = serverDto.Id,
            maxUses = (int?)null,
            expireAfter = InvitationExpireAfter.Infinite,
        }, options: DefaultSerializerOptions);
        
        using var response1 = await clients[0].SendAsync(request1);
        response1.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse1 = await response1.Content.ReadFromJsonAsync<ApiResponse<string>>(DefaultSerializerOptions);
        apiResponse1.Should().NotBeNull();
        apiResponse1.Error.Code.Should().BeNullOrEmpty();
        apiResponse1.Data.Should().NotBeNull();

        string invitationId = apiResponse1.Data;
        
        using var request2 = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request2);
        request2.Content = JsonContent.Create(new {
            serverId = serverDto.Id,
            maxUses = (int?)null,
            expireAfter = InvitationExpireAfter.Infinite,
        }, options: DefaultSerializerOptions);
        
        using var response2 = await clients[0].SendAsync(request2);
        response2.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse2 = await response2.Content.ReadFromJsonAsync<ApiResponse<string>>(DefaultSerializerOptions);
        apiResponse2.Should().NotBeNull();
        apiResponse2.Error.Code.Should().BeNullOrEmpty();
        apiResponse2.Data.Should().NotBeNull();
        
        apiResponse2.Data.Should().Be(invitationId);
    }
}
using Conflux.Application.Dto;
using Conflux.Application.Enums;
using Conflux.Domain;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Conflux.WebApi.Controllers.Server;

namespace Conflux.IntegrationTests.Infrastructure;

partial class IntegrationTestsBase {
    protected static async Task<ServerIdentityDto> QuickSetupServer(HttpClient creatorClient, string serverName, UploadFile? avatar = null) {
        await SetAntiforgeryToken(creatorClient);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/communities");
        SetIdempotencyKey(request);
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent(serverName), nameof(ServerController.CreateServerRequest.Name));

        if (avatar is { } uploadingAvatar) {
            content.Add(new StreamContent(uploadingAvatar.Stream), nameof(ServerController.CreateServerRequest.Avatar), uploadingAvatar.FileName);
        }
        
        request.Content = content;
        
        using var response = await creatorClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerIdentityDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }
    
    protected async Task<(HttpClient[] Clients, ServerIdentityDto Server)> QuickSetupServerScenario(int clientCount, int ownerClientIndex, string serverName) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clientCount);

        HttpClient[] clients = new HttpClient[clientCount];
        
        for (int i = 0; i < clientCount; i++) {
            HttpClient client = Factory.CreateClient();
            clients[i] = client;
        }

        await Parallel.ForAsync(0, clientCount, async (index, _) => {
            await QuickSetupUser(clients[index], index + 1);
        });
        
        ServerIdentityDto serverDto = await QuickSetupServer(clients[ownerClientIndex], serverName);

        return (clients, serverDto);
    }

    protected static async Task<string> CreateServerInvitation(HttpClient client, Guid serverId, Optional<int?> maxUses = default, Optional<InvitationExpireAfter> expireAfter = default) {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new InvitationController.CreateInvitationRequest(
            serverId,
            maxUses,
            expireAfter
        ));
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<string>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }
}
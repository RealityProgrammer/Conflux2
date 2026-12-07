using Conflux.Application.Dto;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Infrastructure;

partial class IntegrationTestsBase {
    private async Task<Guid> QuickSetupDirectConversation(HttpClient senderClient, HttpClient recipientClient, int recipientUserIndex) {
        var recipientUser = GetUser(recipientUserIndex);
        
        Guid requestId = await SendFriendRequest(senderClient, recipientUser.Id!.Value);
        await AcceptFriendRequest(recipientClient, requestId);
        
        await using var dbContext = await CreateDbContext();
        
        var conversationId = await dbContext.Conversations
            .Where(c => c.FriendRequestId == requestId)
            .Select(c => c.Id)
            .SingleAsync();
        
        return conversationId;
    }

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
    
    protected async Task<(HttpClient Client1, HttpClient Client2, Guid ConversationId)> QuickSetupDirectConversationScenario() {
        HttpClient client1 = Factory.CreateClient();
        await QuickSetupUser(client1, 1);
        
        HttpClient client2 = Factory.CreateClient();
        await QuickSetupUser(client2, 2);
            
        Guid conversationId = await QuickSetupDirectConversation(client1, client2, 2);
        
        return (client1, client2, conversationId);
    }
    
    protected async Task<(HttpClient[] Clients, ServerIdentityDto Server)> QuickSetupServerScenario(int clientCount, int ownerClientIndex, string serverName) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clientCount);

        HttpClient[] clients = new HttpClient[clientCount];

        await Parallel.ForAsync(0, clientCount, async (index, _) => {
            HttpClient client = Factory.CreateClient();
            await QuickSetupUser(client, index + 1);

            clients[index] = client;
        });

        ServerIdentityDto serverDto = await QuickSetupServer(clients[ownerClientIndex], serverName);

        return (clients, serverDto);
    }
}
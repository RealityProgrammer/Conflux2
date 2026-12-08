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
    
    protected async Task<(HttpClient Client1, HttpClient Client2, Guid ConversationId)> QuickSetupDirectConversationScenario() {
        HttpClient client1 = Factory.CreateClient();
        await QuickSetupUser(client1, 1);
        
        HttpClient client2 = Factory.CreateClient();
        await QuickSetupUser(client2, 2);
            
        Guid conversationId = await QuickSetupDirectConversation(client1, client2, 2);
        
        return (client1, client2, conversationId);
    }
}
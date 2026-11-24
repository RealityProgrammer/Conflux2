using Conflux.Domain.Entities;
using Conflux.Domain.Repositories;

namespace Conflux.Infrastructure.Repositories;

internal sealed class ConversationRepository(
    ApplicationDbContext dbContext
) : IConversationRepository {
    public void Add(Conversation conversation) {
        dbContext.Conversations.Add(conversation);
    }
    
    public IQueryable<Conversation> AsQueryable() {
        return dbContext.Conversations;
    }

    public async Task<bool> UpdateLatestMessageTime(
        Guid conversationId, 
        DateTimeOffset? time,
        CancellationToken cancellationToken = default
    ) {
        return await dbContext.Conversations
            .Where(c => c.Id == conversationId)
            .ExecuteUpdateAsync(builder => {
                builder.SetProperty(c => c.LatestMessageAt, time);
            }, cancellationToken) > 0;
    }
}
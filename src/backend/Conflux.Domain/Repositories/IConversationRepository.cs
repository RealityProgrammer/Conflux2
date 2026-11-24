using Conflux.Domain.Entities;

namespace Conflux.Domain.Repositories;

public interface IConversationRepository : IRepository<Conversation> {
    Task<bool> UpdateLatestMessageTime(
        Guid conversationId, 
        DateTimeOffset? time, 
        CancellationToken cancellationToken = default
    );
}
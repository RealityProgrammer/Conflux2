using Conflux.Domain.Dto;
using Conflux.Domain.Entities;

namespace Conflux.Domain.Repositories;

public interface IEmojiRepository : IRepository<Emoji> {
    Task<List<EmojiEntryDto>> GetEntriesByServerId(Guid serverId, CancellationToken cancellationToken = default);

    Task<int> CountAccessibleEmojis(
        IReadOnlySet<Guid> emojiIds,
        Guid userId,
        CancellationToken cancellationToken
    );
    
    void Remove(Emoji emoji);
    Task<bool> Delete(Guid id, CancellationToken cancellationToken);
}
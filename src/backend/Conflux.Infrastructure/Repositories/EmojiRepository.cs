using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;

namespace Conflux.Infrastructure.Repositories;

internal sealed class EmojiRepository(
    ApplicationDbContext dbContext
) : IEmojiRepository {
    public async Task<List<EmojiEntryDto>> GetEntriesByServerId(Guid serverId, CancellationToken cancellationToken = default) {
        return await dbContext.Emojis
            .Where(x => x.ServerId == serverId)
            .OrderBy(x => x.ShortCode)
            .Select(x => new EmojiEntryDto(x.Id, x.ShortCode))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountAccessibleEmojis(
        IReadOnlySet<Guid> emojiIds, 
        Guid userId, 
        CancellationToken cancellationToken
    ) {
        if (emojiIds.Count == 0) return 0;
        
        return await dbContext.Emojis
            .Where(e => emojiIds.Contains(e.Id) && e.Server.Members.Any(m => m.UserId == userId && m.Status == MembershipStatus.Active))
            .CountAsync(cancellationToken);
    }

    public void Add(Emoji value) {
        dbContext.Emojis.Add(value);
    }

    public void Remove(Emoji emoji) {
        dbContext.Emojis.Remove(emoji);
    }

    public async Task<bool> Delete(Guid id, CancellationToken cancellationToken) {
        return await dbContext.Emojis.Where(x => x.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public IQueryable<Emoji> AsQueryable() {
        return dbContext.Emojis;
    }
}
using Conflux.Application.Services;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conflux.Application.Features.Conversation;

public sealed record PruneDeletedMessagesCommand(Guid? ConversationId) : ICommand<int>;

public sealed class PruneDeletedMessagesHandler(
    IMessageRepository messageRepository,
    TimeProvider timeProvider,
    IMessageMediaService messageMediaService
) : ICommandHandler<PruneDeletedMessagesCommand, int> {
    // should this be moved to Message?
    public static readonly TimeSpan SoftDeleteDuration = TimeSpan.FromDays(28);
    
    public async ValueTask<int> Handle(PruneDeletedMessagesCommand command, CancellationToken cancellationToken) {
        var utcNow = timeProvider.GetUtcNow();
        var cutoff = utcNow - SoftDeleteDuration;

        var searchQuery = messageRepository
            .AsQueryable()
            .Where(m => m.DeletedAt != null && m.DeletedAt <= cutoff);

        if (command.ConversationId is { } conversationId) {
            searchQuery = searchQuery.Where(m => m.ConversationId == conversationId);
        }

        List<Guid> deletingAttachmentIds = await searchQuery
            .SelectMany(m => m.Attachments)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        await messageMediaService.DeleteAttachments(deletingAttachmentIds, cancellationToken);

        return await searchQuery.ExecuteDeleteAsync(cancellationToken);
    }
}
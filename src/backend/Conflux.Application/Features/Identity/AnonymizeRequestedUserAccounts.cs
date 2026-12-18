using Conflux.Application.Services;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conflux.Application.Features.Identity;

public sealed class AnonymizeRequestedUserAccountsCommand : ICommand;

public sealed class AnonymizeRequestedUserAccountsHandler(
    IUserAccountDeletionRepository userAccountDeletionRepository,
    IUserRepository userRepository,
    TimeProvider timeProvider,
    IAccountDeleteCacheService accountDeleteCacheService,
    IUserMediaService userMediaService,
    ISessionService sessionService,
    ILogger<AnonymizeRequestedUserAccountsHandler> logger
) : ICommandHandler<AnonymizeRequestedUserAccountsCommand> {
    public async ValueTask<Unit> Handle(AnonymizeRequestedUserAccountsCommand command, CancellationToken cancellationToken) {
        var now = timeProvider.GetUtcNow();
        var cutoff = now - UserAccountDeletion.GracePeriodDuration;
        
        // gather ids in batch of 512 rows at once.
        var expiredRequests = await userAccountDeletionRepository
            .AsQueryable()
            .Where(u => 
                u.Status == UserAccountDeleteStatus.Pending && 
                u.CreatedAt <= cutoff)
            .Select(u => new { u.Id, u.UserId })
            .Take(512)
            .ToListAsync(cancellationToken);

        if (expiredRequests.Count == 0) return Unit.Value;
        
        // execute 1 request at a time to update the request sequentially and correctly.
        List<Guid> completedRequestIds = [];

        foreach (var item in expiredRequests) {
            cancellationToken.ThrowIfCancellationRequested();

            try {
                await userMediaService.Purge(item.UserId, cancellationToken);
                await userRepository.AnonymizeUser(item.UserId, cancellationToken);
                await accountDeleteCacheService.Remove(item.UserId);
                await sessionService.RemoveAllSessions(item.UserId);
                
                completedRequestIds.Add(item.Id);
            } catch (OperationCanceledException) {
                throw;
            } catch (Exception ex) {
                logger.LogError(
                    ex,
                    "Failed to prune account deletion request {DeletionRequestId} for user {UserId}. Will retry on next run.",
                    item.Id,
                    item.UserId
                );
            }
        }
        
        // mark as deleted successfully.
        if (completedRequestIds.Count > 0) {
            await userAccountDeletionRepository
                .AsQueryable()
                .Where(d => completedRequestIds.Contains(d.Id))
                .ExecuteUpdateAsync(builder => {
                    builder
                        .SetProperty(d => d.Status, UserAccountDeleteStatus.Deleted)
                        .SetProperty(d => d.AppliedAt, now);
                }, cancellationToken);
        }

        return Unit.Value;
    }
}
using Conflux.Application.Features.Conversation;
using Conflux.Application.Features.Identity;
using Conflux.Application.Features.Notification;
using Conflux.Application.Features.Server;
using Mediator;

namespace Conflux.WebApi.Workers;

internal sealed class DailyPurgeJob(IServiceScopeFactory scopeFactory, ILogger<DailyPurgeJob> logger) {
    public async Task Run(CancellationToken cancellationToken = default) {
        logger.LogInformation("Daily purge job started");
        
        using var scope = scopeFactory.CreateScope();

        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await sender.Send(new PruneInactivateInvitationsCommand(), cancellationToken);
        await sender.Send(new PruneDeletedMessagesCommand(null), cancellationToken);
        await sender.Send(new AnonymizeRequestedUserAccountsCommand(), cancellationToken);
        await sender.Send(new PruneReadMentionNotificationsCommand(), cancellationToken);
    }
}
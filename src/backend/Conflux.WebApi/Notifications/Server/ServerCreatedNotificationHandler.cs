using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record CreatedServerEvent(Guid ServerId);

internal sealed class ServerCreatedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IConnectionTracker connectionTracker
) : INotificationHandler<ServerCreatedNotification> {
    public async ValueTask Handle(ServerCreatedNotification notification, CancellationToken cancellationToken) {
        // notify user (all other connections affect too)
        await hubContext.Clients
            .User(notification.CreatorUserId.ToString())
            .CreatedServer(notification.Adapt<CreatedServerEvent>(), cancellationToken);
        
        // register all connections of this user to join the server group
        var groupName = SignalRGroupNameProvider.GetServerGroupName(notification.ServerId);
        
        foreach (var connectionId in await connectionTracker.GetConnections(notification.CreatorUserId)) {
            await hubContext
                .Groups
                .AddToGroupAsync(connectionId, groupName, cancellationToken);
        }
    }
}
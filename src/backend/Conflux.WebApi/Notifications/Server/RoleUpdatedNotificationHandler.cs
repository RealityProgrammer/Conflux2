using Conflux.Application.Features.Server;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerRoleUpdatedEvent(Guid ServerId, Guid RoleId);

public sealed record ServerDefaultRoleUpdatedEvent(Guid ServerId);

internal sealed class RoleUpdatedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<ServerRoleUpdatedNotification>, INotificationHandler<ServerDefaultRoleUpdatedNotification> {
    public async ValueTask Handle(ServerRoleUpdatedNotification notification, CancellationToken cancellationToken) {
        // not filter connection id just in case some server-side computed field pop up.
        ServerRoleUpdatedEvent @event = new(notification.ServerId, notification.RoleId);
        
        await hubContext.Clients
            .Group(SignalRGroupNames.GetServerGroupName(notification.ServerId))
            .ServerRoleUpdated(@event, cancellationToken);
    }

    public async ValueTask Handle(ServerDefaultRoleUpdatedNotification notification, CancellationToken cancellationToken) {
        ServerDefaultRoleUpdatedEvent @event = new(notification.ServerId);
        
        await hubContext.Clients
            .Group(SignalRGroupNames.GetServerGroupName(notification.ServerId))
            .ServerDefaultRoleUpdated(@event, cancellationToken);
    }
}
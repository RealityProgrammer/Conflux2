using Conflux.Application.Features.Server;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerRoleDeletedEvent(Guid ServerId, Guid RoleId);

internal sealed class RoleDeletedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<ServerRoleDeletedNotification> {
    public async ValueTask Handle(ServerRoleDeletedNotification notification, CancellationToken cancellationToken) {
        string groupName = SignalRGroupNames.GetServerGroupName(notification.ServerId);

        var target = hubContext.Clients.Group(groupName);

        ServerRoleDeletedEvent @event = new(notification.ServerId, notification.RoleId);
        await target.ServerRoleDeleted(@event, cancellationToken);
    }
}
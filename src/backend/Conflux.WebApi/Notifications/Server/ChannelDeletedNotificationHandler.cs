using Conflux.Application.Features.Server;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerChannelDeletedEvent(Guid ServerId, Guid ChannelId);

internal sealed class ChannelDeletedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<ServerChannelDeletedNotification> {
    public async ValueTask Handle(
        ServerChannelDeletedNotification notification, 
        CancellationToken cancellationToken
    ) {
        ServerChannelDeletedEvent @event = new(notification.ServerId, notification.ChannelId);

        await hubContext
            .Clients
            .Group(SignalRGroupNames.GetServerGroupName(notification.ServerId))
            .ServerChannelDeleted(@event, cancellationToken);
    }
}
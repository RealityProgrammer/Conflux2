using Conflux.Application.Features.Server;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerChannelCategoryDeletedEvent(Guid ServerId, Guid CategoryId);

internal sealed class ChannelCategoryDeletedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<ServerChannelCategoryDeletedNotification> {
    public async ValueTask Handle(
        ServerChannelCategoryDeletedNotification notification, 
        CancellationToken cancellationToken
    ) {
        ServerChannelCategoryDeletedEvent @event = new(notification.ServerId, notification.CategoryId);

        await hubContext
            .Clients
            .Group(SignalRGroupNames.GetServerGroupName(notification.ServerId))
            .ServerChannelCategoryDeleted(@event, cancellationToken);
    }
}
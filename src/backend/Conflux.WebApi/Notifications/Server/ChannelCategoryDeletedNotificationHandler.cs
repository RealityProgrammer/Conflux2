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
        string groupName = SignalRGroupNameProvider.GetServerGroupName(notification.ServerId);

        await hubContext
            .Clients
            .Group(groupName)
            .ServerChannelCategoryDeleted(notification.Adapt<ServerChannelCategoryDeletedEvent>(), cancellationToken);
    }
}
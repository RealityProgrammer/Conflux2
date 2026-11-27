using Conflux.Application.Features.Friend;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Friend;

public sealed record FriendRequestRejectedEvent(Guid RequestId, Guid RejecterUserId);

internal sealed class RequestRejectedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<FriendRequestRejectedNotification> {
    public async ValueTask Handle(FriendRequestRejectedNotification notification, CancellationToken cancellationToken) {
        await hubContext.Clients
            .User(notification.SenderUserId.ToString())
            .FriendRequestRejected(notification.Adapt<FriendRequestRejectedEvent>(), cancellationToken);
    }
}
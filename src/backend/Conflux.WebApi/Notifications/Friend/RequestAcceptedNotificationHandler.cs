using Conflux.Application.Features.Friend;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Friend;

public sealed record FriendRequestAcceptedEvent(Guid RequestId, Guid AcceptorUserId);

internal sealed class RequestAcceptedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<FriendRequestAcceptedNotification> {
    public async ValueTask Handle(FriendRequestAcceptedNotification notification, CancellationToken cancellationToken) {
        FriendRequestAcceptedEvent @event = new(notification.RequestId, notification.AcceptorUserId);
        
        await hubContext.Clients
            .User(notification.SenderUserId.ToString())
            .FriendRequestAccepted(@event, cancellationToken);
    }
}
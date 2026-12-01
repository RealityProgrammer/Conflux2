using Conflux.Application.Features.Friend;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Friend;

public sealed record FriendRequestCanceledEvent(Guid RequestId, Guid SenderUserId);

internal sealed class RequestCanceledNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<FriendRequestCanceledNotification> {
    public async ValueTask Handle(FriendRequestCanceledNotification notification, CancellationToken cancellationToken) {
        FriendRequestCanceledEvent @event = new(notification.RequestId, notification.SenderUserId);
        
        await hubContext.Clients
            .User(notification.ReceiverUserId.ToString())
            .FriendRequestCanceled(@event, cancellationToken);
    }
}
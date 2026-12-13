using Conflux.Application.Features.Friend;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Friend;

public sealed record FriendRequestReceivedEvent(Guid RequestId, Guid SenderUserId);

internal sealed class RequestSentNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<FriendRequestReceivedNotification> {
    public async ValueTask Handle(FriendRequestReceivedNotification notification, CancellationToken cancellationToken) {
        FriendRequestReceivedEvent @event = new(notification.RequestId, notification.SenderUserId);
        
        await hubContext.Clients
            .User(notification.ReceiverUserId.ToString())
            .FriendRequestReceived(@event, cancellationToken);
    }
}
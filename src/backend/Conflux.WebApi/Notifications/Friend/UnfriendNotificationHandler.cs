using Conflux.Application.Features.Friend;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Friend;

public sealed record UnfriendedEvent(Guid InvokerUserId);

internal sealed class UnfriendNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<UnfriendNotification> {
    public async ValueTask Handle(UnfriendNotification notification, CancellationToken cancellationToken) {
        UnfriendedEvent @event = new(notification.InvokerUserId);
        
        await hubContext.Clients
            .User(notification.OtherUserId.ToString())
            .Unfriended(@event, cancellationToken);
    }
}
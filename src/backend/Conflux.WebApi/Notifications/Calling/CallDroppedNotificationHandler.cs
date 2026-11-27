using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Calling;

public sealed record DirectCallDroppedEvent(Guid CallId, Guid DropperId);

internal sealed class CallDroppedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<CallDroppedNotification> {
    public async ValueTask Handle(CallDroppedNotification notification, CancellationToken cancellationToken) {
        await hubContext.Clients
            .User(notification.PeerId.ToString())
            .DirectCallDropped(notification.Adapt<DirectCallDroppedEvent>(), cancellationToken);
    }
}
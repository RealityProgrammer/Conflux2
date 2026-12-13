using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Calling;

public sealed record DirectCallAcceptedEvent(Guid CallId, Guid CalleeId);

internal sealed class CallAcceptedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<CallAcceptedNotification> {
    public async ValueTask Handle(CallAcceptedNotification notification, CancellationToken cancellationToken) {
        DirectCallAcceptedEvent @event = new(notification.CallId, notification.CalleeId);
        
        await hubContext.Clients
            .User(notification.CallerId.ToString())
            .DirectCallAccepted(@event, cancellationToken);
    }
}
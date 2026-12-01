using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Calling;

public sealed record DirectCallCanceledEvent(Guid CallId, Guid CallerId);

internal sealed class CallCanceledNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<DirectCallCanceledNotification> {
    public async ValueTask Handle(DirectCallCanceledNotification notification, CancellationToken cancellationToken) {
        DirectCallCanceledEvent @event = new(notification.CallId, notification.CallerId);
        
        await hubContext.Clients
            .User(notification.CalleeId.ToString())
            .DirectCallCanceled(@event, cancellationToken);
    }
}
using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Calling;

public sealed record DirectCallDeniedEvent(Guid CallId, Guid CalleeId);

internal sealed class CallDeniedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<CallDeniedNotification> {
    public async ValueTask Handle(CallDeniedNotification notification, CancellationToken cancellationToken) {
        DirectCallDeniedEvent @event = new(notification.CallId, notification.CalleeId);
        
        await hubContext.Clients
            .User(notification.CallerId.ToString())
            .DirectCallDenied(@event, cancellationToken);
    }
}
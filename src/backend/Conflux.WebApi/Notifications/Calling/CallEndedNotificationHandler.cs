using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Calling;

public sealed record DirectCallEndedEvent(Guid CallId, Guid EnderId);

internal sealed class CallEndedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<CallEndedNotification> {
    public async ValueTask Handle(CallEndedNotification notification, CancellationToken cancellationToken) {
        await hubContext.Clients
            .User(notification.PeerId.ToString())
            .DirectCallEnded(notification.Adapt<DirectCallEndedEvent>(), cancellationToken);
    }
}
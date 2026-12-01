using Conflux.Application.Features.Conversation;
using Conflux.Domain.Dto;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Calling;

public sealed record IncomingCallEvent(Guid CallId, UserIdentityProfileDto CallerProfile);

internal sealed class IncomingCallNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<IncomingCallNotification> {
    public async ValueTask Handle(IncomingCallNotification notification, CancellationToken cancellationToken) {
        IncomingCallEvent @event = new(notification.CallId, notification.CallerProfile);
        
        await hubContext.Clients
            .User(notification.CalleeId.ToString())
            .IncomingDirectCall(@event, cancellationToken);
    }
}
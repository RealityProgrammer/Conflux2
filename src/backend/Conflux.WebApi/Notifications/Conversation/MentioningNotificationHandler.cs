using Conflux.Application.Features.Conversation;
using Conflux.Domain.Dto;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Conversation;

public sealed record MessageMentionReceivedEvent(MentionMessageSource Source);

public sealed class MentioningNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<MentioningNotification> {
    public async ValueTask Handle(MentioningNotification notification, CancellationToken cancellationToken) {
        MessageMentionReceivedEvent @event = new(notification.Source);
        
        await hubContext.Clients
            .Users(notification.MentioningUserIds.Select(uid => uid.ToString()))
            .MessageMentionReceived(@event, cancellationToken);
    }
}
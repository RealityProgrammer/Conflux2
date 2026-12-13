using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Conversation;

public sealed record MessagePinnedEvent(Guid ConversationId, Guid MessageId);

internal sealed class MessagePinnedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<MessagePinnedNotification> {
    public async ValueTask Handle(MessagePinnedNotification notification, CancellationToken cancellationToken) {
        MessagePinnedEvent @event = new(notification.ConversationId, notification.MessageId);
        
        await hubContext.Clients
            .Group(SignalRGroupNames.GetConversationGroupName(notification.ConversationId))
            .MessagePinned(@event, cancellationToken);
    }
}
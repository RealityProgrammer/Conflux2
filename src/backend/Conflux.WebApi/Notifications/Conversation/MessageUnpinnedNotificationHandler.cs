using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Conversation;

public sealed record MessageUnpinnedEvent(Guid ConversationId, Guid MessageId);

internal sealed class MessageUnpinnedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<MessageUnpinnedNotification> {
    public async ValueTask Handle(MessageUnpinnedNotification notification, CancellationToken cancellationToken) {
        MessageUnpinnedEvent @event = new(notification.ConversationId, notification.MessageId);
        
        await hubContext.Clients
            .Group(SignalRGroupNames.GetConversationGroupName(notification.ConversationId))
            .MessageUnpinned(@event, cancellationToken);
    }
}
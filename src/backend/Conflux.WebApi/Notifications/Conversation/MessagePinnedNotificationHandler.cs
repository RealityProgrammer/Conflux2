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
        await hubContext.Clients
            .Group(SignalRGroupNameProvider.GetConversationGroupName(notification.ConversationId))
            .MessagePinned(notification.Adapt<MessagePinnedEvent>(), cancellationToken);
    }
}
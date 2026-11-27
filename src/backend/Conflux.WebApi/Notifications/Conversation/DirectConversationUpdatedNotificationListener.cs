using Conflux.Application.Features.Notification;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Conversation;

public sealed record DirectConversationUpdatedEvent(Guid ConversationId);

public sealed class DirectConversationUpdatedNotificationListener(
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<DirectConversationUpdatedNotification> {
    public async ValueTask Handle(DirectConversationUpdatedNotification notification, CancellationToken cancellationToken) {
        DirectConversationUpdatedEvent @event = notification.Adapt<DirectConversationUpdatedEvent>();
        
        foreach (var userId in notification.ParticipantUserIds) {
            await hubContext.Clients
                .User(userId.ToString())
                .DirectConversationUpdated(@event, cancellationToken);
        }
    }
}
using Conflux.Application.Features.Conversation;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Conversation;

public sealed record MessageDeletedEvent(Guid ConversationId, Guid MessageId);

internal sealed class DeletedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<MessageDeletedNotification> {
    public async ValueTask Handle(MessageDeletedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();
        
        string groupName = SignalRGroupNames.GetConversationGroupName(notification.ConversationId);
        
        var target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);

        MessageDeletedEvent @event = new(notification.ConversationId, notification.MessageId);
        await target.MessageDeleted(@event, cancellationToken);
    }
}
using Conflux.Application.Features.Conversation;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Conversation;

public sealed record MessageReceivedEvent(TimelineMessageDto Message);

internal sealed class MessageReceivedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<MessageReceivedNotification> {
    public async ValueTask Handle(MessageReceivedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();
        
        string groupName = SignalRGroupNames.GetConversationGroupName(notification.Message.ConversationId);
        
        var target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);

        MessageReceivedEvent @event = new(notification.Message);
        await target.MessageReceived(@event, cancellationToken);
    }
}
using Conflux.Application.Dto;
using Conflux.Application.Features.Server;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record EmojiCreatedEvent(Guid ServerId, EmojiDto Emoji);

internal sealed class EmojiCreatedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<EmojiCreatedNotification> {
    public async ValueTask Handle(EmojiCreatedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();

        string groupName = SignalRGroupNameProvider.GetServerGroupName(notification.Emoji.ServerId);
        
        var target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);

        await target.EmojiCreated(notification.Adapt<EmojiCreatedEvent>(), cancellationToken);
    }
}
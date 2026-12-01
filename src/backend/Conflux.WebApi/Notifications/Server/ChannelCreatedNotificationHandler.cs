using Conflux.Application.Features.Server;
using Conflux.Domain.Dto;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerChannelCreatedEvent(Guid ServerId, ServerChannelIdentityDto Channel);

internal sealed class ChannelCreatedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<ServerChannelCreatedNotification> {
    public async ValueTask Handle(
        ServerChannelCreatedNotification notification, 
        CancellationToken cancellationToken
    ) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();

        string groupName = SignalRGroupNames.GetServerGroupName(notification.ServerId);

        var target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);

        ServerChannelCreatedEvent @event = new(notification.ServerId, notification.Channel);
        await target.ServerChannelCreated(@event, cancellationToken);
    }
}
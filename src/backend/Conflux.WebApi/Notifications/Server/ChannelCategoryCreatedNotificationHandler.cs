using Conflux.Application.Features.Server;
using Conflux.Domain.Dto;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerChannelCategoryCreatedEvent(
    Guid ServerId,
    ChannelCategoryIdentityDto CategoryIdentity
);

internal sealed class ChannelCategoryCreatedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<ServerChannelCategoryCreatedNotification> {
    public async ValueTask Handle(
        ServerChannelCategoryCreatedNotification notification, 
        CancellationToken cancellationToken
    ) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();

        string groupName = SignalRGroupNameProvider.GetServerGroupName(notification.ServerId);

        var target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);

        await target.ServerChannelCategoryCreated(notification.Adapt<ServerChannelCategoryCreatedEvent>(), cancellationToken);
    }
}
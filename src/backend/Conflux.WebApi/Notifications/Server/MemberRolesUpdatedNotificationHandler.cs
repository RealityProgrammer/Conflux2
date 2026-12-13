using Conflux.Application.Features.Server;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record MemberRolesUpdatedEvent(
    Guid ServerId,
    Guid MemberUserId,
    Guid MemberId
);

internal sealed class MemberRolesUpdatedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<MemberRolesUpdatedNotification> {
    public async ValueTask Handle(MemberRolesUpdatedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();

        string groupName = SignalRGroupNames.GetServerGroupName(notification.ServerId);
        
        var target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);

        MemberRolesUpdatedEvent @event = new(notification.ServerId, notification.MemberUserId, notification.MemberId);
        await target.MemberRolesUpdated(@event, cancellationToken);
    }
}
using Conflux.Application.Features.Server;
using Conflux.Domain.Enums;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerMemberWarnedEvent(
    Guid ServerId,
    Guid WarnedMemberUserId,
    Guid WarnedMemberId
);

internal sealed class MemberWarnedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<ServerMemberWarnedNotification> {
    public async ValueTask Handle(ServerMemberWarnedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();
        
        // broadcast the notification to whoever has the ability to manage member (except the executor connection).
        string groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ManageMembers);

        IConfluxClient target = string.IsNullOrEmpty(connectionId) ?
            hubContext.Clients.Group(groupName) :
            hubContext.Clients.GroupExcept(groupName, connectionId);

        ServerMemberWarnedEvent @event = new(notification.ServerId, notification.WarnedMemberUserId, notification.WarnedMemberId);
        await target.ServerMemberWarned(@event, cancellationToken);
        
        // broadcast the notification to update moderation log
        groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ReadModerationLogs);
        await hubContext.Clients
            .Group(groupName)
            .UpdateModerationLog(cancellationToken);
    }
}
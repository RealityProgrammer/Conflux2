using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.Domain.Enums;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerMemberBannedEvent(
    Guid ServerId,
    Guid BannedMemberUserId,
    Guid BannedMemberId
);

internal sealed class MemberBannedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor,
    IConnectionTracker connectionTracker
) : INotificationHandler<ServerMemberBannedNotification> {
    public async ValueTask Handle(ServerMemberBannedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();
        
        // broadcast the banned notification to the banned user.
        await hubContext.Clients
            .User(notification.BannedMemberUserId.ToString())
            .BannedFromServer(notification.ServerId, cancellationToken);
        
        // remove the connections of banned users from the server group
        if (await connectionTracker.GetConnections(notification.BannedMemberUserId) is { Count: > 0 } bannedUserConnectionIds) {
            var serverGroupName = SignalRGroupNames.GetServerGroupName(notification.ServerId);
            
            foreach (var connection in bannedUserConnectionIds) {
                await hubContext.Groups.RemoveFromGroupAsync(
                    connection,
                    serverGroupName,
                    cancellationToken
                );
            }
        }

        // broadcast the banned notification to whoever has the ability to manage member
        string groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ManageMembers);

        IConfluxClient target = string.IsNullOrEmpty(connectionId) ?
            hubContext.Clients.Group(groupName) :
            hubContext.Clients.GroupExcept(groupName, connectionId);
        
        ServerMemberBannedEvent @event = new(notification.ServerId,  notification.BannedMemberUserId, notification.BannedMemberId);
        await target.ServerMemberBanned(@event, cancellationToken);
        
        // broadcast the notification to update moderation log
        groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ReadModerationLogs);
        await hubContext.Clients
            .Group(groupName)
            .UpdateModerationLog(cancellationToken);
    }
}
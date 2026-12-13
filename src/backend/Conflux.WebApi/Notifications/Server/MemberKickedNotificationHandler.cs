using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.Domain.Enums;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record KickedFromServerEvent(Guid ServerId);

public sealed record ServerMemberKickedEvent(
    Guid ServerId,
    Guid KickedMemberUserId,
    Guid KickedMemberId
);

internal sealed class MemberKickedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor,
    IConnectionTracker connectionTracker
) : INotificationHandler<ServerMemberKickedNotification> {
    public async ValueTask Handle(ServerMemberKickedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();
        
        // broadcast the banned notification to the kicked user.
        await hubContext.Clients
            .User(notification.KickedMemberUserId.ToString())
            .KickedFromServer(new(notification.ServerId), cancellationToken);
        
        // remove the connections of kicked users from the server group
        if (await connectionTracker.GetConnections(notification.KickedMemberUserId) is { Count: > 0 } kickedUserConnectionIds) {
            var serverGroupName = SignalRGroupNames.GetServerGroupName(notification.ServerId);
            
            foreach (var connection in kickedUserConnectionIds) {
                await hubContext.Groups.RemoveFromGroupAsync(
                    connection,
                    serverGroupName,
                    cancellationToken
                );
            }
        }
        
        // broadcast the notification to members with ManageMembers role (except the executor connection).
        string groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ManageMembers);
        
        IConfluxClient target = string.IsNullOrEmpty(connectionId) ?
            hubContext.Clients.Group(groupName) :
            hubContext.Clients.GroupExcept(groupName, connectionId);

        ServerMemberKickedEvent @event = new(notification.ServerId, notification.KickedMemberUserId, notification.KickedMemberId);
        await target.ServerMemberKicked(@event, cancellationToken);

        // broadcast the notification to update moderation log
        groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ReadModerationLogs);
        await hubContext.Clients
            .Group(groupName)
            .UpdateModerationLog(cancellationToken);
        
        // TODO: remove the user from the server groups
    }
}
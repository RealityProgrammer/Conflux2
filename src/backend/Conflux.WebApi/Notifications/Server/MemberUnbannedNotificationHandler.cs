using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.Domain.Enums;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerMemberUnbannedEvent(
    Guid ServerId,
    Guid UnbannedMemberUserId,
    Guid UnbannedMemberId
);

internal sealed class MemberUnbannedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor,
    IConnectionTracker connectionTracker
) : INotificationHandler<ServerMemberUnbannedNotification> {
    public async ValueTask Handle(ServerMemberUnbannedNotification notification, CancellationToken cancellationToken) {
        // broadcast the banned notification to the kicked user.
        await hubContext.Clients.User(notification.UnbannedMemberUserId.ToString()).UnbannedFromServer(notification.ServerId, cancellationToken);
        
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();

        // add the connections of unbanned users from the server group
        if (await connectionTracker.GetConnections(notification.UnbannedMemberUserId) is { Count: > 0 } unbannedUserConnections) {
            var serverGroupName = SignalRGroupNames.GetServerGroupName(notification.ServerId);
            
            foreach (var connection in unbannedUserConnections) {
                await hubContext.Groups.AddToGroupAsync(
                    connection,
                    serverGroupName,
                    cancellationToken
                );
            }
        }

        // broadcast the notification to whoever has the ability to manage member (except the executor connection).
        string groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ManageMembers);
        
        IConfluxClient target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);
        
        ServerMemberUnbannedEvent @event = new(notification.ServerId, notification.UnbannedMemberUserId, notification.UnbannedMemberId);
        await target.ServerMemberUnbanned(@event, cancellationToken);
        
        // broadcast the notification to update moderation log
        groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ReadModerationLogs);
        await hubContext.Clients
            .Group(groupName)
            .UpdateModerationLog(cancellationToken);
    }
}
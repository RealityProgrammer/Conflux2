using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record UserLeftServerEvent(Guid ServerId, Guid MemberUserId, Guid MemberId);

public sealed record LeftServerEvent(Guid ServerId);

internal sealed class UserLeftServerNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor,
    IConnectionTracker connectionTracker
) : INotificationHandler<UserLeftServerNotification> {
    public async ValueTask Handle(UserLeftServerNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();

        if (await connectionTracker.GetConnections(notification.MemberUserId) is { Count: > 0 } userConnections) {
            if (!string.IsNullOrEmpty(connectionId)) {
                userConnections.Remove(connectionId);
            }

            await hubContext.Clients
                .Clients(userConnections)
                .LeftServer(notification.Adapt<LeftServerEvent>(), cancellationToken);
        }

        if (connectionId != null) {
            await hubContext.Groups.RemoveFromGroupAsync(
                connectionId,
                SignalRGroupNameProvider.GetServerGroupName(notification.ServerId),
                cancellationToken
            );
        }
        
        var groupName = SignalRGroupNameProvider.GetServerGroupName(notification.ServerId);
        
        IConfluxClient target = string.IsNullOrEmpty(connectionId) ?
            hubContext.Clients.Group(groupName) :
            hubContext.Clients.GroupExcept(groupName, connectionId);

        await target.UserLeftServer(notification.Adapt<UserLeftServerEvent>(), cancellationToken);
    }
}

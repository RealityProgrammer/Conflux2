using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record JoinedServerEvent(Guid ServerId);

public sealed record UserJoinedServerEvent(Guid ServerId, Guid MemberUserId, Guid MemberId);

internal sealed class UserJoinedServerNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IConnectionTracker connectionTracker
) : INotificationHandler<UserJoinedServerNotification> {
    public async ValueTask Handle(UserJoinedServerNotification notification, CancellationToken cancellationToken) {
        await hubContext.Clients
            .User(notification.MemberUserId.ToString())
            .JoinedServer(new(notification.ServerId), cancellationToken);
        
        var serverGroupName = SignalRGroupNames.GetServerGroupName(notification.ServerId);

        await hubContext.Clients
            .Group(serverGroupName)
            .UserJoinedServer(new(notification.ServerId, notification.MemberUserId, notification.MemberId), cancellationToken);

        var userConnectionIds = await connectionTracker.GetConnections(notification.MemberUserId);
        
        // register all connections of this user to join the server group
        foreach (var connectionId in userConnectionIds) {
            await hubContext
                .Groups
                .AddToGroupAsync(connectionId, serverGroupName, cancellationToken);
        }
    }
}

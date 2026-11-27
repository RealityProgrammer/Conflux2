using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record JoinedServerEvent(Guid UserId);

public sealed record UserJoinedServerEvent(Guid ServerId, Guid MemberUserId, Guid MemberId);

internal sealed class UserJoinedServerNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IConnectionTracker connectionTracker
) : INotificationHandler<UserJoinedServerNotification> {
    public async ValueTask Handle(UserJoinedServerNotification notification, CancellationToken cancellationToken) {
        await hubContext.Clients
            .User(notification.MemberUserId.ToString())
            .JoinedServer(notification.Adapt<JoinedServerEvent>(), cancellationToken);
        
        var serverGroupName = SignalRGroupNameProvider.GetServerGroupName(notification.ServerId);

        await hubContext.Clients
            .Group(serverGroupName)
            .UserJoinedServer(notification.Adapt<UserJoinedServerEvent>(), cancellationToken);

        // register all connections of this user to join the server group
        foreach (var connectionId in await connectionTracker.GetConnections(notification.MemberUserId)) {
            await hubContext
                .Groups
                .AddToGroupAsync(connectionId, serverGroupName, cancellationToken);
        }
    }
}

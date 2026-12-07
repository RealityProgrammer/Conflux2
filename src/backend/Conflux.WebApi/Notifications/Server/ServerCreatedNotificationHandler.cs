using Conflux.Application.Dto;
using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record CreatedServerEvent(ServerIdentityDto Server);

internal sealed class ServerCreatedNotificationHandler(
    IHttpContextAccessor httpContextAccessor,
    ICurrentUserService currentUserService,
    IConnectionTracker connectionTracker,
    IHubContext<GatewayHub, IConfluxClient> hubContext
) : INotificationHandler<ServerCreatedNotification> {
    public async ValueTask Handle(ServerCreatedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();
        
        // notify all other connections of user
        var userId = currentUserService.UserId!.Value;

        var otherConnections = await connectionTracker.GetConnections(userId);
        if (!string.IsNullOrEmpty(connectionId)) {
            otherConnections.Remove(connectionId);
        }

        await hubContext.Clients
            .Clients([..otherConnections.Where(cid => cid != connectionId)])
            .CreatedServer(new(notification.Server), cancellationToken);
        
        // register all connections of this user to join the server group
        var groupName = SignalRGroupNames.GetServerGroupName(notification.Server.Id);

        if (!string.IsNullOrEmpty(connectionId)) {
            await hubContext
                .Groups
                .AddToGroupAsync(connectionId, groupName, cancellationToken);
        }
        
        foreach (var iteratingUserId in otherConnections) {
            await hubContext
                .Groups
                .AddToGroupAsync(iteratingUserId, groupName, cancellationToken);
        }
    }
}
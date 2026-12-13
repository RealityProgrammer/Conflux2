using Conflux.Application.Dto;
using Conflux.Application.Features.Server;
using Conflux.Domain.Enums;
using Conflux.WebApi.SignalR;
using Mapster;
using Mediator;
using Microsoft.AspNetCore.SignalR;

namespace Conflux.WebApi.Notifications.Server;

public sealed record ServerRoleCreatedEvent(Guid ServerId, ServerRoleDto Role);

internal sealed class RoleCreatedNotificationHandler(
    IHubContext<GatewayHub, IConfluxClient> hubContext,
    IHttpContextAccessor httpContextAccessor
) : INotificationHandler<ServerRoleCreatedNotification> {
    public async ValueTask Handle(ServerRoleCreatedNotification notification, CancellationToken cancellationToken) {
        string? connectionId = 
            httpContextAccessor.HttpContext?.Request.Headers["X-SignalR-Connection-Id"].FirstOrDefault();

        string groupName = SignalRGroupNames.GetServerPermissionGroupName(notification.ServerId, ServerPermission.ManageRoles);

        var target = string.IsNullOrEmpty(connectionId)
            ? hubContext.Clients.Group(groupName)
            : hubContext.Clients.GroupExcept(groupName, connectionId);

        ServerRoleCreatedEvent @event = new(notification.ServerId, notification.Role);
        await target.ServerRoleCreated(@event, cancellationToken);
    }
}
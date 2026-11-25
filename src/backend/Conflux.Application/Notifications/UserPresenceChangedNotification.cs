using Conflux.Domain.Enums;

namespace Conflux.Application.Notifications;

public record UserPresenceChangedNotification(
    Guid UserId,
    PresenceStatus OldStatus, 
    PresenceStatus NewStatus
) : INotification;
namespace Conflux.Application.Features.Notification;

public sealed record DirectConversationUpdatedNotification(
    Guid ConversationId,
    IReadOnlyCollection<Guid> ParticipantUserIds
) : INotification;
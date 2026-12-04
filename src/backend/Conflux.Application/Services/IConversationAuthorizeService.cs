using Conflux.Application.Enums;
using Conflux.Domain;

namespace Conflux.Application.Services;

public interface IConversationAuthorizeService {
    Task<Result> CanReadMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
    Task<Result> CanSendMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
    Task<Result> CanEditMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
    Task<Result> CanDeleteMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
    Task<Result> CanPinMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
    Task<Result> CanUnpinMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
}
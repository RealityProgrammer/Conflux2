using Conflux.Application.Features.Server;
using Conflux.Application.Services;
using Conflux.Domain;

namespace Conflux.Application.Pipelines;

public class ServerMemberInteractAuthorizationBehaviour<TMessage, TResponse>(
    ICurrentUserService currentUserService,
    IServerMemberAuthorizeInfoProvider memberAuthorizeInfoProvider
) : IPipelineBehavior<TMessage, TResponse> where TMessage : IServerMemberInteractCommand where TResponse : IResult<TResponse> {
    public async ValueTask<TResponse> Handle(
        TMessage message, 
        MessageHandlerDelegate<TMessage, TResponse> next, 
        CancellationToken cancellationToken
    ) {
        if (currentUserService.UserId is not { } userId) {
            return TResponse.Failure(Errors.InvalidIdentifier());
        }
        
        var executorPermissionsResult = await memberAuthorizeInfoProvider.GetUserAuthorizeInfo(message.ServerId, userId, cancellationToken);
        if (!executorPermissionsResult.IsSuccess) {
            return TResponse.Failure(executorPermissionsResult.Error);
        }

        var interactingMemberPermissionsResult = await memberAuthorizeInfoProvider.GetUserAuthorizeInfo(message.ServerId, message.InteractMemberUserId, cancellationToken);
        if (!interactingMemberPermissionsResult.IsSuccess) {
            return TResponse.Failure(interactingMemberPermissionsResult.Error);
        }

        if (executorPermissionsResult.Value!.AuthorizeLevel < interactingMemberPermissionsResult.Value!.AuthorizeLevel) {
            return TResponse.Failure(Errors.Forbidden("User's authorize level must be greater or equals to authorize level of interacting member."));
        }
        
        return await next(message, cancellationToken);
    }
}
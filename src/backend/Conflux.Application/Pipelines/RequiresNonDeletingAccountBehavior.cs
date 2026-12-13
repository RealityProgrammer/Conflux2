using Conflux.Application.Features;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Enums;

namespace Conflux.Application.Pipelines;

internal sealed class RequiresNonDeletingAccountBehavior<TMessage, TResponse>(
    ICurrentUserService currentUserService,
    IAccountDeleteCacheService accountDeleteCacheService
) : IPipelineBehavior<TMessage, TResponse> where TMessage : IMessage where TResponse : IResult<TResponse> {
    public async ValueTask<TResponse> Handle(
        TMessage request, 
        MessageHandlerDelegate<TMessage, TResponse> next, 
        CancellationToken cancellationToken)
    {
        if (request is IAllowDeletingAccount) {
            return await next(request, cancellationToken);
        }
        
        if (currentUserService.UserId is not { } userId) {
            return TResponse.Failure(Errors.InvalidIdentifier());
        }

        AccountDeletionStatus status = 
            await accountDeleteCacheService.Check(userId, cancellationToken);

        if (status != AccountDeletionStatus.None) {
            return TResponse.Failure(Errors.RequireNonDeletingAccount());
        }
        
        return await next(request, cancellationToken);
    }
}
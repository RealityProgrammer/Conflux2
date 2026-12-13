using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;

namespace Conflux.Application.Features.Server;

public sealed record GetServerMemberAuthorizeInfoQuery(Guid ServerId) : IQuery<Result<ServerMemberAuthorizeInfoDto>>;

public sealed class GetServerMemberAuthorizeInfoHandler(
    ICurrentUserService currentUserService,
    IServerMemberAuthorizeInfoProvider memberAuthorizeInfoProvider
) : IQueryHandler<GetServerMemberAuthorizeInfoQuery, Result<ServerMemberAuthorizeInfoDto>> {
    public async ValueTask<Result<ServerMemberAuthorizeInfoDto>> Handle(
        GetServerMemberAuthorizeInfoQuery query, 
        CancellationToken cancellationToken
    ) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        return await memberAuthorizeInfoProvider.GetUserAuthorizeInfo(query.ServerId, userId, cancellationToken);
    }
}
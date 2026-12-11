using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;

namespace Conflux.Application.Features.Server;

public sealed record GetUserServerAuthorizationInfoQuery(
    Guid CommunityServerId,
    Guid UserId
) : IQuery<Result<ServerMemberAuthorizeInfoDto>>;

public sealed class GetUserServerAuthorizationInfoHandler(
    IServerMemberAuthorizeInfoProvider provider
) : IQueryHandler<GetUserServerAuthorizationInfoQuery, Result<ServerMemberAuthorizeInfoDto>> {
    public async ValueTask<Result<ServerMemberAuthorizeInfoDto>> Handle(
        GetUserServerAuthorizationInfoQuery query, 
        CancellationToken cancellationToken
    ) {
        return await provider.GetUserAuthorizeInfo(query.CommunityServerId, query.UserId, cancellationToken);
    }
}
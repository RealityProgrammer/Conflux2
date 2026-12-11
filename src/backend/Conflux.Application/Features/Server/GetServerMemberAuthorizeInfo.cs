using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;

namespace Conflux.Application.Features.Server;

public sealed record GetServerMemberAuthorizeInfoQuery(Guid ServerId, Guid UserId) : IQuery<Result<ServerMemberAuthorizeInfoDto>>;

public sealed class GetServerMemberAuthorizeInfoHandler(
    IServerMemberAuthorizeInfoProvider memberAuthorizeInfoProvider
) : IQueryHandler<GetServerMemberAuthorizeInfoQuery, Result<ServerMemberAuthorizeInfoDto>> {
    public async ValueTask<Result<ServerMemberAuthorizeInfoDto>> Handle(
        GetServerMemberAuthorizeInfoQuery query, 
        CancellationToken cancellationToken
    ) {
        return await memberAuthorizeInfoProvider.GetUserAuthorizeInfo(query.ServerId, query.UserId, cancellationToken);
    }
}
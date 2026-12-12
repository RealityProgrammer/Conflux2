using Conflux.Domain;
using Conflux.Domain.Dto;

namespace Conflux.Application.Services;

public interface IServerMemberAuthorizeInfoProvider {
    Task<Result<ServerMemberAuthorizeInfoDto>> GetUserAuthorizeInfo(
        Guid serverId, 
        Guid userId, 
        CancellationToken cancellationToken = default
    );

    Task<Result<ServerMemberAuthorizeInfoDto>> GetMemberAuthorizeInfo(
        Guid serverId,
        Guid memberId,
        CancellationToken cancellationToken = default
    );

    Task<Result<Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>>> GetUsersAuthorizeInfo(
        Guid serverId,
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default
    );
}
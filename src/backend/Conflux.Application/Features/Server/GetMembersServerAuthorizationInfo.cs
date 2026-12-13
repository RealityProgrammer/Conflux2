using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;

namespace Conflux.Application.Features.Server;

public sealed record GetMembersServerAuthorizationInfoQuery(
    IReadOnlyCollection<GetServerMemberAuthorizeKey> Keys
) : IQuery<Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>>;

public sealed class GetMembersServerAuthorizationInfoHandler(
    IServerMemberAuthorizeInfoProvider memberAuthorizeInfoProvider,
    IServerMemberAuthorizeInfoCacheService cacheService
) : IQueryHandler<GetMembersServerAuthorizationInfoQuery, Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>> {
    public async ValueTask<Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>> Handle(
        GetMembersServerAuthorizationInfoQuery query, 
        CancellationToken cancellationToken
    ) {
        // keyed by member id
        Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>> finalResults = new(query.Keys.Count);
        
        // handle the worst case that the composite keys has multiple server ids.
        var groupedRequests = query.Keys.GroupBy(k => k.ServerId);

        // reusable collection between each server group
        List<Guid> missingUserIds = [];
        
        foreach (var serverGroup in groupedRequests) {
            Guid serverId = serverGroup.Key;
            List<Guid> userIds = [..serverGroup.Select(k => k.UserId)];
            
            Dictionary<Guid, Guid> userIdToMemberId = serverGroup.ToDictionary(k => k.UserId, k => k.MemberId);
            
            // process cache hits
            var cacheHits = 
                await cacheService.GetUsersAuthorizeInfo(serverId, userIds, cancellationToken);

            foreach ((_, ServerMemberAuthorizeInfoDto authInfo) in cacheHits) {
                finalResults.Add(authInfo.MemberId, Result<ServerMemberAuthorizeInfoDto>.Success(authInfo));
            }
            
            if (cacheHits.Count == userIds.Count) {
                continue;
            }
            
            missingUserIds.Clear();
            missingUserIds.EnsureCapacity(userIds.Count - cacheHits.Count);
            
            foreach (var userId in userIds) {
                if (!cacheHits.ContainsKey(userId)) {
                    missingUserIds.Add(userId);
                }
            }

            Result<Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>> missRead = 
                await memberAuthorizeInfoProvider.GetUsersAuthorizeInfo(serverId, missingUserIds, cancellationToken);

            if (missRead is { IsSuccess: true, Value: { } reads }) {
                foreach ((Guid userId, Result<ServerMemberAuthorizeInfoDto> authInfo) in reads) {
                    var memberId = userIdToMemberId[userId];
                    finalResults.Add(memberId, authInfo);
                }
            }
        }
        
        return finalResults;
    }
}
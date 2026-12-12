using Conflux.Application.Dto;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Collections.Specialized;

namespace Conflux.Application.Services.Implementations;

internal sealed class ServerMemberAuthorizeInfoProvider(
    IServerMemberRepository memberRepository,
    IServerMemberAuthorizeInfoCacheService cacheService,
    IServerDefaultRoleAuthorizeProvider defaultRoleAuthorizeProvider,
    TimeProvider timeProvider
) : IServerMemberAuthorizeInfoProvider {
    private static readonly ServerPermission[] AllPermissions = Enum.GetValues<ServerPermission>();

    private static readonly HashSet<ServerPermission> OwnerEffectivePermissions = [..AllPermissions];
    
    public async Task<Result<ServerMemberAuthorizeInfoDto>> GetUserAuthorizeInfo(
        Guid serverId, 
        Guid userId, 
        CancellationToken cancellationToken = default
    ) {
        if (await cacheService.GetUserAuthorizeInfo(serverId, userId, cancellationToken) is { } cached) {
            return Result<ServerMemberAuthorizeInfoDto>.Success(cached);
        }

        CommunityServerMember? member = await memberRepository.AsQueryable()
            .AsNoTracking()
            .Where(m => m.CommunityServerId == serverId && m.UserId == userId && m.Status == MembershipStatus.Active)
            .Include(m => m.Roles)
            .ThenInclude(r => r.Permissions)
            .FirstOrDefaultAsync(cancellationToken);

        if (member == null) {
            return Errors.ResourceNotFound("Community Server Member", [
                new(nameof(CommunityServerMember.CommunityServerId), serverId.ToString()),
                new(nameof(CommunityServerMember.UserId), userId.ToString()),
            ]);
        }

        if (member.Roles.Any(role => role.SpecialRoleType == SpecialRoleType.Owner)) {
            ServerMemberAuthorizeInfoDto ownerDto = new(
                member.Id,
                int.MaxValue,
                OwnerEffectivePermissions,
                [.. member.Roles.Select(role => new MemberRoleDto(role.Id, role.SpecialRoleType, role.Name))],
                false
            );
            
            await cacheService.SetUserAuthorizeInfo(serverId, userId, ownerDto, cancellationToken);
            
            return Result<ServerMemberAuthorizeInfoDto>.Success(ownerDto);
        }

        ServerRoleDto? defaultRoleDto = await defaultRoleAuthorizeProvider.Get(serverId, cancellationToken);
        
        if (defaultRoleDto == null) {
            return Errors.ResourceNotFound("Default server role", [
                new(nameof(CommunityServerRole.CommunityServerId), serverId.ToString()),
            ]);
        }

        ServerMemberAuthorizeInfoDto dto = CreateMemberAuthorizationInfoDto(member, defaultRoleDto, timeProvider.GetUtcNow());
        await cacheService.SetUserAuthorizeInfo(serverId, userId, dto, CancellationToken.None);
        
        return Result<ServerMemberAuthorizeInfoDto>.Success(dto);
    }

    public async Task<Result<ServerMemberAuthorizeInfoDto>> GetMemberAuthorizeInfo(
        Guid serverId,
        Guid memberId, 
        CancellationToken cancellationToken = default
    ) {
        // fetch server and user id from member and call GetUserPermissions, should be fast enough
        var ids = await memberRepository.AsQueryable().AsNoTracking()
            .Where(r => r.CommunityServerId == serverId && r.Id == memberId)
            .Select(r => new {
                r.CommunityServerId,
                r.UserId,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (ids == null) {
            return Errors.ResourceNotFound("Community Server Member", [
                new(nameof(CommunityServerMember.CommunityServerId), serverId.ToString()),
                new(nameof(CommunityServerMember.Id), memberId.ToString()),
            ]);
        }

        return await GetUserAuthorizeInfo(ids.CommunityServerId, ids.UserId, cancellationToken);
    }

    public async Task<Result<Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>>> GetUsersAuthorizeInfo(
        Guid serverId,
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default
    ) {
        if (userIds.Count == 0) return Result<Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>>.Success([]);
        
        ServerRoleDto? defaultServerRoleAuthorizeDto =
            await defaultRoleAuthorizeProvider.Get(serverId, cancellationToken);
        
        if (defaultServerRoleAuthorizeDto == null) {
            return Errors.ResourceNotFound("Default server role", [
                new(nameof(CommunityServerRole.CommunityServerId), serverId.ToString()),
            ]);
        }
        
        Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>> results = new(userIds.Count);
        Dictionary<Guid, ServerMemberAuthorizeInfoDto> cacheBackfills = new(userIds.Count);

        List<CommunityServerMember> members = await memberRepository.AsQueryable()
            .AsNoTracking()
            .Where(m => m.CommunityServerId == serverId && userIds.Contains(m.UserId))
            .Include(r => r.Roles)
            .ThenInclude(r => r.Permissions)
            .ToListAsync(cancellationToken);
        
        var membersByUserId = members.ToDictionary(m => m.UserId);

        foreach (var userId in userIds) {
            if (await cacheService.GetUserAuthorizeInfo(serverId, userId, cancellationToken) is { } cached) {
                cacheBackfills[userId] = cached;
                results[userId] = Result<ServerMemberAuthorizeInfoDto>.Success(cached);

                continue;
            }
            
            if (!membersByUserId.TryGetValue(userId, out var member)) {
                results[userId] = Errors.ResourceNotFound($"Community server member (CommunityServerId = {serverId}, UserId = {userId})");
                continue;
            }

            // Handle Owner
            if (member.Roles.Any(mr => mr.SpecialRoleType == SpecialRoleType.Owner)) {
                ServerMemberAuthorizeInfoDto ownerDto = new(
                    member.Id,
                    int.MaxValue,
                    OwnerEffectivePermissions,
                    [.. member.Roles.Select(r => new MemberRoleDto(r.Id, r.SpecialRoleType, r.Name))],
                    false
                );

                cacheBackfills[userId] = ownerDto;
                results[userId] = Result<ServerMemberAuthorizeInfoDto>.Success(ownerDto);
                continue;
            }

            ServerMemberAuthorizeInfoDto dto = CreateMemberAuthorizationInfoDto(member, defaultServerRoleAuthorizeDto, timeProvider.GetUtcNow());

            cacheBackfills[userId] = dto;
            results[userId] = Result<ServerMemberAuthorizeInfoDto>.Success(dto);
        }

        if (cacheBackfills.Count > 0) {
            await cacheService.SetUsersAuthorizeInfo(serverId, cacheBackfills, CancellationToken.None);
        }

        return Result<Dictionary<Guid, Result<ServerMemberAuthorizeInfoDto>>>.Success(results);
    }

    private static ServerMemberAuthorizeInfoDto CreateMemberAuthorizationInfoDto(
        CommunityServerMember member, 
        ServerRoleDto defaultRole,
        DateTimeOffset currentTime
    ) {
        // ordering by descending the authorize level to make calculate effective permissions hit with Enable
        // state as soon as possible
        List<ServerRoleAuthorizeDto> roleAuthInfo = [
            ..member.Roles.Select(role => new ServerRoleAuthorizeDto(
                role.SpecialRoleType,
                role.AuthorizeLevel,
                role.Permissions.ToDictionary(p => p.Permission, p => p.State))
            )
            .Append(new(SpecialRoleType.Default, defaultRole.AuthorizeLevel, defaultRole.Permissions))
            .OrderByDescending(r => r.AuthorizeLevel),
        ];

        HashSet<ServerPermission> effectivePermissions =
            member.BanExpireAt == null || currentTime >= member.BanExpireAt ?
                CalculateEffectivePermissions(roleAuthInfo) :
                [];

        ServerMemberAuthorizeInfoDto dto = new(
            member.Id,
            roleAuthInfo[0].AuthorizeLevel, // highest value
            effectivePermissions,
            [..member.Roles
                .OrderByDescending(role => role.AuthorizeLevel)
                .Select(role => new MemberRoleDto(role.Id, role.SpecialRoleType, role.Name)),
            ],
            member.BanExpireAt != null && member.BanExpireAt <= currentTime
        );

        return dto;
    }
    
    private static HashSet<ServerPermission> CalculateEffectivePermissions(
        List<ServerRoleAuthorizeDto> rolesAuthorizationInfo
    ) {
        // rolesAuthorizationInfo is ordered descending by authorize level, so any state that is not Inherit
        // will be the final value, so we can use break to escape as soon as possible.
        
        HashSet<ServerPermission> effectivePermissions = [];

        foreach (var permission in AllPermissions) {
            bool enabled = false;

            foreach (var authInfo in rolesAuthorizationInfo) {
                if (!authInfo.Permissions.TryGetValue(permission, out var state) || state == PermissionState.Inherit) {
                    continue;
                }
                
                enabled = state == PermissionState.Enable;
                break;
            }

            if (enabled) {
                effectivePermissions.Add(permission);
            }
        }

        return effectivePermissions;
    }
}
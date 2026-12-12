using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using MemoryPack;
using StackExchange.Redis;

namespace Conflux.Infrastructure.Services;

internal sealed partial class ServerDefaultRoleAuthorizeProvider(
    ICommunityServerRoleRepository roleRepository,
    IConnectionMultiplexer connectionMultiplexer,
    ILogger<ServerDefaultRoleAuthorizeProvider> logger
) : IServerDefaultRoleAuthorizeProvider {
    private readonly IDatabase _database = connectionMultiplexer.GetDatabase();
    
    public async Task<ServerRoleDto?> Get(Guid serverId, CancellationToken cancellationToken = default) {
        string key = $"server:{serverId}";
        byte[]? cached = (byte[]?)await _database.HashGetAsync(key, "default_role");

        if (cached != null) {
            try {
                if (MemoryPackSerializer.Deserialize<CacheValue>(cached) is { } deserialized) {
                    return new(deserialized.Id, "Default", deserialized.Permissions, deserialized.AuthorizeLevel);
                }
            } catch (Exception e) {
                logger.LogWarning(e, "Failed to deserialize cached default role info for server {sid}.", serverId);
            }
        }
        
        var info = await roleRepository
            .AsQueryable()
            .Where(r => r.CommunityServerId == serverId && r.SpecialRoleType == SpecialRoleType.Default)
            .Include(r => r.Permissions)
            .Select(r => new CacheValue(
                r.Id,
                r.AuthorizeLevel,
                r.Permissions.Select(p => KeyValuePair.Create(p.Permission, p.State)).ToDictionary()
            ))
            .FirstOrDefaultAsync(cancellationToken);

        if (info == null) {
            return null;
        }
        
        await _database.HashSetAsync(key, "default_role", MemoryPackSerializer.Serialize(info));
        return new(info.Id, "Default", info.Permissions, info.AuthorizeLevel);
    }

    public async Task Remove(Guid serverId) {
        string key = $"server:{serverId}";
        
        await _database.HashDeleteAsync(key, "default_role");
    }

    [MemoryPackable]
    private sealed partial record CacheValue(
        Guid Id, 
        int AuthorizeLevel, 
        IReadOnlyDictionary<ServerPermission, PermissionState> Permissions
    );
}
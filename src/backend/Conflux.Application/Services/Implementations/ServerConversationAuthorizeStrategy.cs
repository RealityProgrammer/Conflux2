using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conflux.Application.Services.Implementations;

public class ServerConversationAuthorizeStrategy(
    IServerMemberRepository serverMemberRepository,
    IConversationRepository conversationRepository,
    IServerMemberAuthorizeInfoProvider serverMemberAuthorizeInfoProvider
) : IConversationAuthorizeStrategy {
    public ConversationType ConversationType => ConversationType.Server;

    public async Task<bool> CanReadMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default) {
        if (await GetServerId(userId, conversationId, cancellationToken) is not { } serverId) {
            return false;
        }

        var permissions = 
            await serverMemberAuthorizeInfoProvider.GetUserAuthorizeInfo(serverId, userId, cancellationToken);

        return permissions.IsSuccess && permissions.Value!.EffectivePermissions.Contains(ServerPermission.ReadMessage);
    }

    public async Task<bool> CanSendMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default) {
        if (await GetServerId(userId, conversationId, cancellationToken) is not { } serverId) {
            return false;
        }

        var permissions = 
            await serverMemberAuthorizeInfoProvider.GetUserAuthorizeInfo(serverId, userId, cancellationToken);

        return permissions.IsSuccess && permissions.Value!.EffectivePermissions.Contains(ServerPermission.SendMessage);
    }

    public async Task<bool> CanEditMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default) {
        if (await GetServerId(userId, conversationId, cancellationToken) is not { } serverId) {
            return false;
        }

        var permissions = 
            await serverMemberAuthorizeInfoProvider.GetUserAuthorizeInfo(serverId, userId, cancellationToken);

        return permissions.IsSuccess && permissions.Value!.EffectivePermissions.Contains(ServerPermission.EditMessage);
    }

    public async Task<bool> CanDeleteMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default) {
        if (await GetServerId(userId, conversationId, cancellationToken) is not { } serverId) {
            return false;
        }

        var permissions = 
            await serverMemberAuthorizeInfoProvider.GetUserAuthorizeInfo(serverId, userId, cancellationToken);

        return permissions.IsSuccess && permissions.Value!.EffectivePermissions.Contains(ServerPermission.DeleteMessage);
    }
    
    public async Task<bool> CanPinMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default) {
        if (await GetServerId(userId, conversationId, cancellationToken) is not { } serverId) {
            return false;
        }

        var permissions = 
            await serverMemberAuthorizeInfoProvider.GetUserAuthorizeInfo(serverId, userId, cancellationToken);

        return permissions.IsSuccess && permissions.Value!.EffectivePermissions.Contains(ServerPermission.PinMessage);
    }
    
    public async Task<bool> CanUnpinMessage(Guid userId, Guid conversationId, CancellationToken cancellationToken = default) {
        if (await GetServerId(userId, conversationId, cancellationToken) is not { } serverId) {
            return false;
        }

        var permissions = 
            await serverMemberAuthorizeInfoProvider.GetUserAuthorizeInfo(serverId, userId, cancellationToken);

        return permissions.IsSuccess && permissions.Value!.EffectivePermissions.Contains(ServerPermission.UnpinMessage);
    }

    private async Task<Guid?> GetServerId(Guid userId, Guid conversationId, CancellationToken cancellationToken = default) {
        return await conversationRepository
            .AsQueryable()
            .Where(c => c.Id == conversationId && c.Type == ConversationType.Server && c.Channel != null)
            .Where(c => serverMemberRepository.AsQueryable().Any(m =>
                m.CommunityServerId == c.Channel!.CommunityServerId &&
                m.UserId == userId &&
                m.Status == MembershipStatus.Active
            ))
            .Select(c => c.Channel!.CommunityServerId)
            .Cast<Guid?>()
            .FirstOrDefaultAsync(cancellationToken);
    }
}
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conflux.Application.Features.Server;

public sealed record UpdateMemberRolesCommand(
    Guid ServerId,
    Guid InteractMemberUserId,
    IReadOnlyCollection<Guid> AddRoleIds,
    IReadOnlyCollection<Guid> RemoveRoleIds
) : ICommand<Result>, IServerMemberInteractCommand {
    public IEnumerable<ServerPermission> RequiredPermissions => [
        ServerPermission.ManageMembers, 
        ServerPermission.UpdateMemberRoles,
    ];
}

public sealed record MemberRolesUpdatedNotification(
    Guid ServerId,
    Guid MemberUserId,
    Guid MemberId
) : INotification;

public sealed class UpdateMemberRolesHandler(
    IServerMemberRepository memberRepository,
    IServerMemberAuthorizeInfoCacheService serverMemberAuthorizeInfoCacheService,
    IUnitOfWork unitOfWork,
    IMediator mediator,
    ILogger<UpdateMemberRolesHandler> logger
) : ICommandHandler<UpdateMemberRolesCommand, Result> {
    public async ValueTask<Result> Handle(UpdateMemberRolesCommand command, CancellationToken cancellationToken) {
        var serverId = command.ServerId;
        var updatedMemberUserId = command.InteractMemberUserId;
        
        var updatedMember = await memberRepository.AsQueryable()
            .Where(m => m.CommunityServerId == serverId && m.UserId == updatedMemberUserId)
            .Include(m => m.Roles)
            .Include(m => m.CommunityServer)
            .ThenInclude(m => m.Roles)
            .FirstOrDefaultAsync(cancellationToken);
        
        if (updatedMember == null) {
            return Errors.ResourceNotFound("Server member", [
                new(nameof(CommunityServerMember.CommunityServerId), serverId.ToString()),
                new(nameof(CommunityServerMember.UserId), updatedMemberUserId.ToString()),
            ]);
        }
        
        // apply removal
        if (command.RemoveRoleIds is { Count: > 0 } removeRoleIds) {
            foreach (var roleId in removeRoleIds) {
                var roleToRemove = updatedMember.Roles.FirstOrDefault(r => r.Id == roleId);
                
                // only allow removal non-special roles
                if (roleToRemove is { SpecialRoleType: SpecialRoleType.None }) {
                    updatedMember.Roles.Remove(roleToRemove);
                }
            }
        }
        
        // apply add
        if (command.AddRoleIds is { Count: > 0 } addRoleIds) {
            var rolesToAdd = updatedMember.CommunityServer.Roles
                .Where(r => r.SpecialRoleType == SpecialRoleType.None && addRoleIds.Contains(r.Id) && updatedMember.Roles.All(mr => mr.Id != r.Id))
                .ToList();

            foreach (var roleToAdd in rolesToAdd) {
                updatedMember.Roles.Add(roleToAdd);
            }
        }
        
        // recalculate the highest authorization role
        if (updatedMember.Roles.Count == 0) {
            var defaultRole = updatedMember.CommunityServer.Roles.First(r => r.SpecialRoleType == SpecialRoleType.Default);

            updatedMember.HighestAuthorizeRole = defaultRole;
            updatedMember.HighestAuthorizeLevel = defaultRole.AuthorizeLevel;
        } else {
            var highest = updatedMember.Roles.OrderByDescending(r => r.AuthorizeLevel).First();
            
            updatedMember.HighestAuthorizeRole = highest;
            updatedMember.HighestAuthorizeLevel = highest.AuthorizeLevel;
        }

        try {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        } catch (OperationCanceledException) {
            throw;
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while updating roles for member.");
            return Errors.UnexpectedError();
        }

        await serverMemberAuthorizeInfoCacheService.DeleteUserAuthorizeInfo(serverId, updatedMemberUserId, CancellationToken.None);
        await mediator.Publish(new MemberRolesUpdatedNotification(updatedMember.CommunityServerId, updatedMember.UserId, updatedMember.Id), CancellationToken.None);
            
        return Result.Success();
    }
}
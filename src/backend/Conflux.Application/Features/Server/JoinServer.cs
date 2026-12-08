using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conflux.Application.Features.Server;

public sealed record JoinServerCommand(string InvitationId) : ICommand<Result<ServerIdentityDto>>;

public sealed record UserJoinedServerNotification(Guid ServerId, Guid MemberUserId, Guid MemberId) : INotification;

public sealed class JoinServerHandler(
    ICurrentUserService currentUserService,
    IInvitationRepository invitationRepository,
    IServerMemberRepository memberRepository,
    ICommunityServerRoleRepository serverRoleRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IPublisher publisher,
    ILogger<JoinServerHandler> logger
) : ICommandHandler<JoinServerCommand, Result<ServerIdentityDto>> {
    private const int MaxRetries = 5;
    
    public async ValueTask<Result<ServerIdentityDto>> Handle(JoinServerCommand command, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        for (int attempt = 0; attempt < MaxRetries; attempt++) {
            await unitOfWork.BeginTransactionAsync(cancellationToken);

            try {
                // access invitation normally
                Invitation? invitation = await invitationRepository
                    .AsQueryable()
                    .Include(i => i.CommunityServer)
                    .Where(i => i.Id == command.InvitationId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (invitation == null) {
                    await unitOfWork.RollbackAsync(cancellationToken);
                    return Errors.ResourceNotFound("Invitation", [
                        new(nameof(Invitation.Id), command.InvitationId),
                    ]);
                }
                
                var serverId = invitation.CommunityServerId;

                // check invitation expire and max used
                var now = timeProvider.GetUtcNow();

                if (invitation.ExpiresAt.HasValue && invitation.ExpiresAt.Value <= now) {
                    await unitOfWork.RollbackAsync(cancellationToken);
                    return Errors.ResourceExpired("Invitation");
                }

                if (invitation.MaxUses.HasValue && invitation.CurrentUses >= invitation.MaxUses.Value) {
                    await unitOfWork.RollbackAsync(cancellationToken);
                    return Errors.ResourceMaxUsed("Invitation");
                }

                // check member status
                var member = await memberRepository.AsQueryable()
                    .Where(m => m.CommunityServerId == serverId && m.UserId == userId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (member is { Status: MembershipStatus.Active }) {
                    await unitOfWork.RollbackAsync(cancellationToken);
                    return Errors.AlreadyJoinedServer();
                }

                // mutate
                invitation.CurrentUses++;
                invitation.LastUsedAt = now;

                // assign the highest authorize role info to the default role, no need to create a n-n join row because
                // all member always have default role (implicitly).
                var defaultRoleInfo = await serverRoleRepository
                    .AsQueryable()
                    .Where(r => r.CommunityServerId == serverId && r.SpecialRoleType == SpecialRoleType.Default)
                    .Select(r => new { r.Id, r.AuthorizeLevel })
                    .SingleAsync(cancellationToken);

                if (member != null) {
                    member.Status = MembershipStatus.Active;
                    member.CreatedAt = now;
                    member.HighestAuthorizeRoleId = defaultRoleInfo.Id;
                    member.HighestAuthorizeLevel = defaultRoleInfo.AuthorizeLevel;
                } else {
                    member = new() {
                        UserId = userId,
                        CommunityServerId = serverId,
                        Status = MembershipStatus.Active,
                        HighestAuthorizeRoleId = defaultRoleInfo.Id,
                        HighestAuthorizeLevel = defaultRoleInfo.AuthorizeLevel,
                    };

                    memberRepository.Add(member);
                }

                // attempt save, might throw concurrency exception
                await unitOfWork.SaveChangesAsync(cancellationToken);
                await unitOfWork.CommitAsync(cancellationToken);

                await publisher.Publish(new UserJoinedServerNotification(serverId, userId, member.Id), CancellationToken.None);
                
                return Result<ServerIdentityDto>.Success(invitation.CommunityServer.Adapt<ServerIdentityDto>());
            } catch (DbUpdateConcurrencyException) {
                await unitOfWork.RollbackAsync(cancellationToken);
                
                if (attempt == MaxRetries - 1) {
                    logger.LogWarning("Invitation {InvitationId} experienced concurrency issue and exhausted max retries.", command.InvitationId);
                    return Errors.UnexpectedError();
                }
            } catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) {
                await unitOfWork.RollbackAsync(cancellationToken);
                
                return Errors.AlreadyJoinedServer();
            } catch (OperationCanceledException) {
                await unitOfWork.RollbackAsync(cancellationToken);
                throw;
            } catch (Exception e) {
                await unitOfWork.RollbackAsync(cancellationToken);
                logger.LogError(e, "Exception thrown while joining server.");
                return Errors.UnexpectedError();
            }
        }
        
        return Errors.UnexpectedError();
    }
}

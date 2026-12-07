using Conflux.Application.Enums;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Collections.Frozen;

namespace Conflux.Application.Features.Server;

public sealed record CreateServerInvitationCommand(
    Guid ServerId,
    int? MaxUses,
    InvitationExpireAfter ExpireAfter
) : ICommand<Result<string>>, IServerCommand {
    public IEnumerable<ServerPermission> RequiredPermissions => [ServerPermission.CreateInvitation];
}

public sealed class CreateServerInvitationCommandValidator : AbstractValidator<CreateServerInvitationCommand> {
    public CreateServerInvitationCommandValidator() {
        RuleFor(c => c.MaxUses)
            .InclusiveBetween(1, 500_000)
            .WithMessage(ValidationMessages.NumericalValueBetweenInclusive);

        RuleFor(c => c.ExpireAfter)
            .IsInEnum()
            .WithMessage(ValidationMessages.EnumUndefinedValue);
    }
}

public sealed class CreateServerInvitationHandler(
    IInvitationRepository invitationRepository,
    ICommunityServerRepository communityServerRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<CreateServerInvitationHandler> logger
) : ICommandHandler<CreateServerInvitationCommand, Result<string>> {
    private static readonly FrozenDictionary<InvitationExpireAfter, TimeSpan?> ExpirationTimespanLookup = new Dictionary<InvitationExpireAfter, TimeSpan?> {
        [InvitationExpireAfter.FiveMinutes] = TimeSpan.FromMinutes(5),
        [InvitationExpireAfter.FifteenMinutes] = TimeSpan.FromMinutes(15),
        [InvitationExpireAfter.ThirtyMinutes] = TimeSpan.FromMinutes(30),
        [InvitationExpireAfter.OneHour] = TimeSpan.FromHours(1),
        [InvitationExpireAfter.TwoHours] = TimeSpan.FromHours(2),
        [InvitationExpireAfter.ThreeHours] = TimeSpan.FromHours(3),
        [InvitationExpireAfter.SixHours] = TimeSpan.FromHours(6),
        [InvitationExpireAfter.TwelveHours] = TimeSpan.FromHours(12),
        [InvitationExpireAfter.OneDay] = TimeSpan.FromDays(1),
        [InvitationExpireAfter.OneWeek] = TimeSpan.FromDays(7),
        [InvitationExpireAfter.TwoWeeks] = TimeSpan.FromDays(14),
        [InvitationExpireAfter.FourWeeks] = TimeSpan.FromDays(28),
        [InvitationExpireAfter.Infinite] = null,
    }.ToFrozenDictionary();
    
    public async ValueTask<Result<string>> Handle(CreateServerInvitationCommand command, CancellationToken cancellationToken) {
        // special treatment for infinite invitation so that user can't spam create infinite invitation and clog the database
        if (command is { ExpireAfter: InvitationExpireAfter.Infinite, MaxUses: null }) {
            var permanentInviteId = await invitationRepository
                .AsQueryable()
                .Where(i => i.MaxUses == null && i.ExpiresAt == null && i.CommunityServerId == command.ServerId)
                .Select(i => i.Id)
                .FirstOrDefaultAsync(cancellationToken);
            
            if (permanentInviteId != null) {
                return Result<string>.Success(permanentInviteId);
            }
        }
        
        bool hasServer = await communityServerRepository
            .AsQueryable()
            .AnyAsync(i => i.Id == command.ServerId, cancellationToken);

        if (!hasServer) {
            return Errors.ResourceNotFound("Community server", [
                new(nameof(CommunityServer.Id), command.ServerId.ToString()),
            ]);
        }
        
        // TODO: Check active cap
        Invitation invitation = new Invitation {
            Id = Invitation.GenerateKey(),
            CommunityServerId = command.ServerId,
            MaxUses = command.MaxUses,
            ExpiresAt = command.ExpireAfter == InvitationExpireAfter.Infinite ? 
                null : 
                timeProvider.GetUtcNow() + ExpirationTimespanLookup.GetValueOrDefault(command.ExpireAfter, TimeSpan.FromMinutes(5)),
        };
        
        invitationRepository.Add(invitation);
        
        try {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        } catch (OperationCanceledException) {
            throw;
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while creating invitation for server {id}.", command.ServerId);
            return Errors.UnexpectedError();
        }
        
        return Result<string>.Success(invitation.Id);
    }
}
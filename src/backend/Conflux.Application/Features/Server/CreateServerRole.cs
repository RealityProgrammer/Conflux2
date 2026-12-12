using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;

namespace Conflux.Application.Features.Server;

public sealed record CreateServerRoleCommand(
    Guid ServerId,
    string Name
) : ICommand<Result<ServerRoleDto>>, IServerCommand {
    public IEnumerable<ServerPermission> RequiredPermissions => [ServerPermission.ManageRoles, ServerPermission.CreateRole];
}

public sealed class CreateServerRoleCommandValidator : AbstractValidator<CreateServerRoleCommand> {
    public CreateServerRoleCommandValidator() {
        RuleFor(c => c.Name)
            .NotNull()
            .WithMessage(ValidationMessages.PropertyRequired)
            .NotEmpty()
            .WithMessage(ValidationMessages.StringNotEmpty)
            .MaximumLength(32)
            .WithMessage(ValidationMessages.StringLengthBetween);
    }
}

public sealed record ServerRoleCreatedNotification(
    Guid ServerId,
    ServerRoleDto Role
) : INotification;

public sealed class CreateServerRoleHandler(
    ICurrentUserService currentUserService,
    ICommunityServerRepository communityServerRepository,
    ICommunityServerRoleRepository serverRoleRepository,
    IUnitOfWork unitOfWork,
    IMediator mediator
) : ICommandHandler<CreateServerRoleCommand, Result<ServerRoleDto>> {
    public async ValueTask<Result<ServerRoleDto>> Handle(CreateServerRoleCommand command, CancellationToken cancellationToken) {
        Guid userId = currentUserService.UserId!.Value;
        Guid serverId = command.ServerId;

        if (!await communityServerRepository.Exists(serverId, cancellationToken)) {
            return Errors.ResourceNotFound("Community Server", [
                new(nameof(CommunityServer.Id), serverId.ToString()),
            ]);
        }
        
        CommunityServerRole role = new() {
            CommunityServerId = serverId,
            Name = command.Name,
            CreatorUserId = userId,
            AuthorizeLevel = 1,
            SpecialRoleType = SpecialRoleType.None,
        };

        serverRoleRepository.Add(role);

        try {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        } catch (OperationCanceledException) {
            throw;
        } catch {
            return Errors.UnexpectedError();
        }

        ServerRoleDto dto = new(
            role.Id,
            role.Name,
            role.Permissions.ToDictionary(p => p.Permission, p => p.State),
            role.AuthorizeLevel
        );

        await mediator.Publish(new ServerRoleCreatedNotification(serverId, dto), CancellationToken.None);
        
        return Result<ServerRoleDto>.Success(dto);
    }
}
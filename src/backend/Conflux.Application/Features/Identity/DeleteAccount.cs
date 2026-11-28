using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conflux.Application.Features.Identity;

public sealed record DeleteAccountCommand(
    UserAccountDeleteReason Reason,
    string? ExtraMessage,
    string RestorationPassword
) : ICommand<Result>;

public sealed class DeleteAccountCommandValidator : AbstractValidator<DeleteAccountCommand> {
    public DeleteAccountCommandValidator() {
        RuleFor(c => c.Reason)
            .IsInEnum()
            .WithMessage(ValidationMessages.EnumUndefinedValue);
        
        RuleFor(c => c.ExtraMessage)
            .MaximumLength(255)
            .WithMessage(ValidationMessages.StringMaxLength);

        RuleFor(c => c.RestorationPassword)
            .NotNull()
            .WithMessage(ValidationMessages.PropertyRequired)
            .NotEqual(string.Empty)
            .WithMessage(ValidationMessages.StringNotEmpty);
    }
}

public sealed class DeleteAccountHandler(
    ICurrentUserService currentUserService,
    IUserAccountDeletionRepository userAccountDeletionRepository,
    IUnitOfWork unitOfWork,
    ILogger<DeleteAccountHandler> logger,
    ISessionService sessionService,
    IAccountDeleteCacheService accountDeleteCacheService,
    IPasswordHasher<object> passwordHasher
) : ICommandHandler<DeleteAccountCommand, Result> {
    public async ValueTask<Result> Handle(DeleteAccountCommand command, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        // no need to check if account already have a request here, RequiresNonDeletingAccountBehavior already done it
        
        // if user is already having a pending request, return success
        bool hasPendingRequest = await userAccountDeletionRepository
            .AsQueryable()
            .Where(r => r.UserId == userId && r.Status == UserAccountDeleteStatus.Pending)
            .AnyAsync(cancellationToken);

        if (hasPendingRequest) {
            return Errors.PendingAccountDeletionExists();
        }
        
        string hashedPassword = passwordHasher.HashPassword(new(), command.RestorationPassword);

        UserAccountDeletion request = new() {
            UserId = userId,
            Reason = command.Reason,
            ExtraMessage = command.ExtraMessage?.Trim(),
            Status = UserAccountDeleteStatus.Pending,
            RestorationPasswordHash = hashedPassword,
        };

        userAccountDeletionRepository.Add(request);

        try {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        } catch (OperationCanceledException) {
            throw;
        } catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } postgresException) {
            if (postgresException.ConstraintName == "FK_UserAccountDeletions_AspNetUsers_UserId") {
                return Errors.NoUserFoundFromId();
            }

            logger.LogError(e, "Exception thrown while adding UserAccountDeletion.");
            return Errors.UnexpectedError();
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while adding UserAccountDeletion.");
            return Errors.UnexpectedError();
        }

        await sessionService.RemoveAllSessions(userId);
        await accountDeleteCacheService.Remove(userId);

        return Result.Success();
    }
}
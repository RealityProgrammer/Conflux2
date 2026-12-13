using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace Conflux.Application.Features.User;

public sealed record SetNamesCommand(
    string UserName,
    string DisplayName
) : ICommand<Result>;

public sealed class SetNamesCommandValidator : AbstractValidator<SetNamesCommand> {
    public SetNamesCommandValidator() {
        RuleFor(x => x.UserName)
            .NotNull()
            .WithMessage(ValidationMessages.PropertyRequired)
            .NotEmpty()
            .WithMessage(ValidationMessages.StringNotEmpty)
            .Length(8, 64)
            .WithMessage(ValidationMessages.StringLengthBetween);
        
        RuleFor(x => x.DisplayName)
            .NotNull()
            .WithMessage(ValidationMessages.PropertyRequired)
            .NotEmpty()
            .WithMessage(ValidationMessages.StringNotEmpty)
            .Length(8, 48)
            .WithMessage(ValidationMessages.StringLengthBetween);
    }
}

public sealed class SetNamesCommandHandler(
    ICurrentUserService currentUserService,
    UserManager<ApplicationUser> userManager,
    IUnitOfWork unitOfWork
) : ICommandHandler<SetNamesCommand, Result> {
    public async ValueTask<Result> Handle(SetNamesCommand request, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        ApplicationUser? user = await userManager.FindByIdAsync(userId.ToString());

        if (user == null) {
            return Errors.ResourceNotFound("User", [
                new(nameof(ApplicationUser.Id), userId.ToString()),
            ]);
        }

        if (user.IsUserNameLocked) {
            return Errors.Forbidden("Names are already set and locked.");
        }

        await unitOfWork.BeginTransactionAsync(cancellationToken);

        try {
            IdentityResult result = await userManager.SetUserNameAsync(user, request.UserName.Trim());

            if (!result.Succeeded) {
                var firstError = result.Errors.First();
                return Result.Failure(firstError.Code, firstError.Description);
            }

            user.DisplayName = request.DisplayName.Trim();
            
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);

            return Result.Success();
        } catch (OperationCanceledException) {
            throw;
        } catch {
            await unitOfWork.RollbackAsync(cancellationToken);
            return Errors.UnexpectedError();
        }
    }
}
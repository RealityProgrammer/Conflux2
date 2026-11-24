using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using System.Diagnostics.CodeAnalysis;

namespace Conflux.Application.Features.User;

public sealed record SetUserNamesCommand(
    string UserName,
    string DisplayName
) : ICommand<Result>;

[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
public sealed class SetUserNamesCommandValidator : AbstractValidator<SetUserNamesCommand> {
    public SetUserNamesCommandValidator() {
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

public sealed class SetupUserProfileHandler(
    ICurrentUserService currentUserService,
    UserManager<ApplicationUser> userManager,
    IUnitOfWork unitOfWork
) : ICommandHandler<SetUserNamesCommand, Result> {
    public async ValueTask<Result> Handle(SetUserNamesCommand request, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        ApplicationUser? user = await userManager.FindByIdAsync(userId.ToString());

        if (user == null) {
            return Errors.NoUserFoundFromId();
        }

        await unitOfWork.BeginTransactionAsync(cancellationToken);

        try {
            IdentityResult result = await userManager.SetUserNameAsync(user, request.UserName);

            if (!result.Succeeded) {
                var firstError = result.Errors.First();
                return Result.Failure(firstError.Code, firstError.Description);
            }

            user.DisplayName = request.DisplayName;
            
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
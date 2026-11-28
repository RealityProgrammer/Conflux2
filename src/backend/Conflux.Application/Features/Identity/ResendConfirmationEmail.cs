using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace Conflux.Application.Features.Identity;

public sealed record ResendConfirmationEmailCommand : ICommand<Result>, IAllowDeletingAccount;

public sealed class ResendConfirmationEmailHandler(
    ICurrentUserService currentUserService,
    UserManager<ApplicationUser> userManager,
    IAuthMailService authMailService
) : ICommandHandler<ResendConfirmationEmailCommand, Result> {
    public async ValueTask<Result> Handle(ResendConfirmationEmailCommand request, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user == null) {
            return Errors.ResourceNotFound("User", [
                new(nameof(ApplicationUser.Id), userId.ToString()),
            ]);
        }

        if (user.EmailConfirmed) {
            return Errors.UserAlreadyVerified();
        }
        
        string confirmCode = await userManager.GenerateEmailConfirmationTokenAsync(user);
        return await authMailService.SendConfirmationEmail(user.Email!, confirmCode);
    }
}
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace Conflux.Application.Features.Identity;

public sealed record ConfirmEmailCommand(string Email, string ConfirmationCode) : ICommand<Result>, IAllowDeletingAccount;

public sealed class ConfirmEmailHandler(
    UserManager<ApplicationUser> userManager,
    ILogger<ConfirmEmailHandler> logger
) : ICommandHandler<ConfirmEmailCommand, Result> {
    public async ValueTask<Result> Handle(ConfirmEmailCommand request, CancellationToken cancellationToken) {
        var email = request.Email;
        var user = await userManager.FindByEmailAsync(email);

        if (user == null) {
            return Errors.ResourceNotFound("User", [
                new(nameof(ApplicationUser.Email), email),
            ]);
        }

        if (user.EmailConfirmed) {
            return Errors.UserAlreadyVerified();
        }
        
        var decodedToken = Base64UrlEncoder.DecodeBytes(request.ConfirmationCode);
        var code = Encoding.UTF8.GetString(decodedToken);
        IdentityResult result = await userManager.ConfirmEmailAsync(user, code);
        
        if (result.Succeeded) {
            return Result.Success();
        }

        if (result.Errors.Any(c => c.Code == nameof(IdentityErrorDescriber.InvalidToken))) {
            return Errors.InvalidConfirmationCode();
        }

        logger.LogWarning("Unexpected identity error(s) while confirming email '{email}' (Errors: [{errs}]).", email, string.Join(", ", result.Errors.Select(e => e.Code)));
        return Errors.UnexpectedError();
    }
}
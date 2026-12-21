using Conflux.Application.Services;
using Conflux.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace Conflux.Application.Features.Identity;

public sealed record SendPasswordResetMailCommand(string Email) : ICommand, IAllowDeletingAccount;

public sealed class SendPasswordResetMailHandler(
    IAuthMailService authMailService,
    UserManager<ApplicationUser> userManager,
    ILogger<SendPasswordResetMailHandler> logger
) : ICommandHandler<SendPasswordResetMailCommand> {
    public async ValueTask<Unit> Handle(SendPasswordResetMailCommand command, CancellationToken cancellationToken) {
        ApplicationUser? user = await userManager.FindByEmailAsync(command.Email);

        if (user == null) {
            return Unit.Value;
        }

        string resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
        await authMailService.SendPasswordResetEmail(user.Email!, resetToken);
        
        return Unit.Value;
    }
}
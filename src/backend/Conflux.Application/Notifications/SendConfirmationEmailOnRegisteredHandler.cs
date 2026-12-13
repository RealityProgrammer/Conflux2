using Conflux.Application.Features.Identity;
using Conflux.Application.Services;
using Conflux.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace Conflux.Application.Notifications;

public sealed class SendConfirmationEmailOnRegisteredHandler(
    IAuthMailService authMailService,
    UserManager<ApplicationUser> userManager
) : INotificationHandler<UserRegisteredNotification> {
    public async ValueTask Handle(
        UserRegisteredNotification notification, 
        CancellationToken cancellationToken
    ) {
        string confirmCode = await userManager.GenerateEmailConfirmationTokenAsync(notification.User);
        await authMailService.SendConfirmationEmail(notification.User.Email!, confirmCode);
    }
}
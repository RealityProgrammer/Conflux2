using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace Conflux.Application.Features.User;

public sealed record GetUserAuthorizationInfoQuery : IQuery<Result<UserAuthorizationInfo>>, IAllowDeletingAccount;

public sealed class GetUserAuthorizationInfoHandler(
    ICurrentUserService currentUserService,
    UserManager<ApplicationUser> userManager,
    IAccountDeleteCacheService accountDeleteCacheService
) : IQueryHandler<GetUserAuthorizationInfoQuery, Result<UserAuthorizationInfo>> {
    public async ValueTask<Result<UserAuthorizationInfo>> Handle(GetUserAuthorizationInfoQuery query, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user == null) {
            return Errors.ResourceNotFound("User", [
                new(nameof(ApplicationUser.Id), userId.ToString()),
            ]);
        }
        
        var deleteStatus = await accountDeleteCacheService.Check(user.Id, cancellationToken);

        if (deleteStatus is not AccountDeletionStatus.None and not AccountDeletionStatus.Pending) {
            return Errors.InvalidCredentials();
        }

        var userRoles = await userManager.GetRolesAsync(user);
        bool isPendingDeletion = deleteStatus == AccountDeletionStatus.Pending;
        
        return Result<UserAuthorizationInfo>.Success(new(
            user.Id,
            user.EmailConfirmed,
            isPendingDeletion,
            user.IsUserNameLocked,
            userRoles.AsReadOnly(),
            []
        ));
    }
}
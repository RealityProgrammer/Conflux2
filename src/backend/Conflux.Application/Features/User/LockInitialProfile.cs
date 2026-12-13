using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conflux.Application.Features.User;

public sealed record LockInitialProfileCommand : ICommand<Result>;

public sealed class LockInitialProfileHandler(
    ICurrentUserService currentUserService,
    IUserRepository userRepository
) : ICommandHandler<LockInitialProfileCommand, Result> {
    public async ValueTask<Result> Handle(LockInitialProfileCommand command, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        int updated = await userRepository
            .AsQueryable()
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(builder => {
                builder.SetProperty(u => u.IsUserNameLocked, true);
            }, cancellationToken);

        return updated > 0 ? 
            Result.Success() : 
            Errors.ResourceNotFound("User", [
                new(nameof(ApplicationUser.Id), userId.ToString()),
            ]);
    }
}
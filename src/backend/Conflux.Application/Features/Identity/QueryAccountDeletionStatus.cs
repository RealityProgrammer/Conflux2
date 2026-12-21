using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conflux.Application.Features.Identity;

public sealed record QueryAccountDeletionStatus : IQuery<Result<AccountDeletionStatusDto>>, IAllowDeletingAccount;

public sealed class QueryAccountDeletionStatusHandler(
    ICurrentUserService currentUserService,
    IUserAccountDeletionRepository userAccountDeletionRepository
) : IQueryHandler<QueryAccountDeletionStatus, Result<AccountDeletionStatusDto>> {
    public async ValueTask<Result<AccountDeletionStatusDto>> Handle(
        QueryAccountDeletionStatus query,
        CancellationToken cancellationToken
    ) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }

        var deletion = await userAccountDeletionRepository
            .AsQueryable()
            .AsNoTracking()
            .Where(u => u.UserId == userId && u.Status == UserAccountDeleteStatus.Pending)
            .FirstOrDefaultAsync(cancellationToken);

        if (deletion == null) {
            return Errors.NoPendingAccountDeletion();
        }

        return Result<AccountDeletionStatusDto>.Success(new(
            deletion.CreatedAt,
            deletion.CreatedAt + UserAccountDeletion.GracePeriodDuration,
            deletion.Reason,
            deletion.ExtraMessage
        ));
    }
}

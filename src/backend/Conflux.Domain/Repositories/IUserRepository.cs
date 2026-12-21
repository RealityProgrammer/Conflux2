using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;

namespace Conflux.Domain.Repositories;

public interface IUserRepository : IRepository<ApplicationUser> {
    Task<Result<UserIdentityProfileDto>> GetIdentityProfile(
        Guid userId, 
        CancellationToken cancellationToken = default
    );
    
    Task<List<UserIdentityProfileDto>> GetIdentityProfiles(
        IReadOnlyCollection<Guid> userIds, 
        CancellationToken cancellationToken = default
    );
    
    Task<int?> IncrementAvatarVersion(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> DeleteAvatarVersion(Guid userId, CancellationToken cancellationToken = default);
    
    Task<int?> IncrementBannerVersion(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> DeleteBannerVersion(Guid userId, CancellationToken cancellationToken = default);

    Task<Result<PresenceStatus>> GetManualPresenceStatus(Guid userId, CancellationToken cancellationToken = default);
    
    Task<bool> AnonymizeUser(Guid userId, CancellationToken cancellationToken = default);
    Task<int> AnonymizeUsers(IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default);
}
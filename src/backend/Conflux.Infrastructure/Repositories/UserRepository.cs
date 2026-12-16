using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Mapster;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;

namespace Conflux.Infrastructure.Repositories;

internal sealed class UserRepository(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    TimeProvider timeProvider
) : IUserRepository {
    public IQueryable<ApplicationUser> AsQueryable() {
        return userManager.Users;
    }

    public void Add(ApplicationUser value) {
        userManager.CreateAsync(value);
    }

    public async Task<Result<UserIdentityProfileDto>> GetIdentityProfile(Guid userId, CancellationToken cancellationToken = default) {
        UserIdentityProfileDto? result = await dbContext.Users
            .Where(u => u.Id == userId)
            .ProjectToType<UserIdentityProfileDto>()
            .FirstOrDefaultAsync(cancellationToken);

        if (result == null) {
            return Errors.ResourceNotFound("User", [
                new(nameof(ApplicationUser.Id), userId.ToString()),
            ]);
        }

        return Result<UserIdentityProfileDto>.Success(result);
    }

    public async Task<List<UserIdentityProfileDto>> GetIdentityProfiles(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default
    ) {
        return await dbContext.Users
            .Where(u => userIds.Contains(u.Id))
            .ProjectToType<UserIdentityProfileDto>()
            .ToListAsync(cancellationToken);
    }

    public async Task<Result<PresenceStatus>> GetManualPresenceStatus(Guid userId, CancellationToken cancellationToken = default) {
        var result = await dbContext.Users
            .Where(u => u.Id == userId)
            .Select(u => u.ManualPresenceStatus)
            .Cast<PresenceStatus?>()
            .FirstOrDefaultAsync(cancellationToken);

        if (result == null) {
            return Errors.ResourceNotFound("User", [
                new(nameof(ApplicationUser.Id), userId.ToString()),
            ]);
        }

        return Result<PresenceStatus>.Success(result.Value);
    }

    public async Task<bool> AnonymizeUser(Guid userId, CancellationToken cancellationToken = default) {
        var user = await dbContext.Users
            .Where(u => u.Id == userId && u.DeletedAt == null)
            .FirstOrDefaultAsync(cancellationToken);

        if (user == null) return false;
        
        AnonymizeUser(user, timeProvider.GetUtcNow());

        return await dbContext.SaveChangesAsync(cancellationToken) > 0;
    }

    public async Task<int> AnonymizeUsers(IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default) {
        if (userIds.Count == 0) return 0;

        var now = timeProvider.GetUtcNow();
        
        // expensive asf but what can we do...
        var users = await dbContext.Users
            .Where(u => userIds.Contains(u.Id) && u.DeletedAt == null)
            .ToListAsync(cancellationToken);

        if (users.Count == 0) return 0;
        
        foreach (var user in users) {
            AnonymizeUser(user, now);
        }

        return await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static void AnonymizeUser(ApplicationUser user, DateTimeOffset now) {
        string randomName = RandomNumberGenerator.GetString("0123456789abcdefghijklmnopqrstuvwxyz", 32);

        user.Email = $"ghostuser_{randomName}@purged.gone";
        user.NormalizedEmail = $"GHOSTUSER_{randomName.ToUpperInvariant()}@PURGED.GONE";
        user.EmailConfirmed = false;
        user.TwoFactorEnabled = false;
        user.UserName = $"ghostuser_{randomName}";
        user.NormalizedUserName = $"GHOSTUSER_{randomName}";
        user.DisplayName = $"ghostuser_{randomName}";
        user.PasswordHash = "PURGED_PASSWORD";
        user.PhoneNumber = null;
        user.PhoneNumberConfirmed = false;
        user.AvatarVersion = null;
        user.BannerVersion = null;
        user.Biography = null;
        user.Pronouns = null;
        user.DeletedAt = now;
        user.LockoutEnd = null;
        user.ManualPresenceStatus = PresenceStatus.Invisible;
        user.ConcurrencyStamp = null;
        user.SecurityStamp = null;
    }

    public async Task<int?> IncrementAvatarVersion(Guid userId, CancellationToken cancellationToken = default) {
        var list = await dbContext.Database.SqlQuery<int>(
            $"""
            UPDATE "AspNetUsers"
            SET 
                "AvatarVersion" = coalesce("AvatarVersion", 0) + 1
            WHERE "Id" = {userId}
            RETURNING "AvatarVersion"
            """
        ).ToListAsync(cancellationToken);

        return list.FirstOrDefault();
    }

    public async Task<bool> DeleteAvatarVersion(Guid userId, CancellationToken cancellationToken = default) {
        return await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(builder => {
                builder.SetProperty(u => u.AvatarVersion, (int?)null);
            }, cancellationToken) > 0;
    }
    
    public async Task<int?> IncrementBannerVersion(Guid userId, CancellationToken cancellationToken = default) {
        var list = await dbContext.Database.SqlQuery<int>(
            $"""
             UPDATE "AspNetUsers"
             SET 
                 "BannerVersion" = coalesce("BannerVersion", 0) + 1
             WHERE "Id" = {userId}
             RETURNING "BannerVersion"
             """
        ).ToListAsync(cancellationToken);
        
        return list.FirstOrDefault();
    }

    public async Task<bool> DeleteBannerVersion(Guid userId, CancellationToken cancellationToken = default) {
        return await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(builder => {
                builder.SetProperty(u => u.BannerVersion, (int?)null);
            }, cancellationToken) > 0;
    }
}
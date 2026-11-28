using Conflux.Application.Options;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Humanizer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Conflux.Application.Features.User;

public sealed record UpdateProfileCommand(
    Optional<string> DisplayName,
    Optional<string?> Pronouns,
    Optional<string?> Biography,
    Optional<PresenceStatus> ManualPresenceStatus,
    Optional<Stream?> Avatar,
    Optional<Stream?> Banner
) : ICommand<Result<UpdateProfileResult>>;

public sealed class UpdateProfileCommandValidator : AbstractValidator<UpdateProfileCommand> {
    public UpdateProfileCommandValidator(IOptions<MediaOptions> mediaOptions) {
        var options = mediaOptions.Value;

        RuleFor(c => c.DisplayName)
            .Must(p => !p.HasValue || p.Value is { Length: >= 8 and <= 48 })
            .WithMessage(string.Format(ValidationMessages.StringLengthBetween_Format, 8, 48));

        RuleFor(c => c.Pronouns)
            .Must(p => !p.HasValue || p.Value is not { Length: > 32 })
            .WithMessage(string.Format(ValidationMessages.StringMaxLength_Format, 32));
        
        RuleFor(c => c.Biography)
            .Must(p => !p.HasValue || p.Value is not { Length: > 255 })
            .WithMessage(string.Format(ValidationMessages.StringMaxLength_Format, 255));

        RuleFor(c => c.ManualPresenceStatus)
            .Must(p => !p.HasValue || Enum.IsDefined(p.Value))
            .WithMessage(ValidationMessages.EnumUndefinedValue);
        
        RuleFor(c => c.Avatar)
            .Must(stream => !stream.HasValue || stream.Value == null || stream.Value.Length <= options.MaxAvatarSize)
            .WithMessage(string.Format(ValidationMessages.FileMaxLength_Format, options.MaxAvatarSize.Bytes().Humanize(), options.MaxAvatarSize));
        
        RuleFor(c => c.Banner)
            .Must(stream => !stream.HasValue || stream.Value == null || stream.Value.Length <= options.MaxBannerSize)
            .WithMessage(string.Format(ValidationMessages.FileMaxLength_Format, options.MaxBannerSize.Bytes().Humanize(), options.MaxBannerSize));
    }
}

public sealed class UpdateProfileResult {
    public Optional<int?> AvatarVersion { get; set; }
    public Optional<int?> BannerVersion { get; set; }
}

public sealed class UpdateProfileHandler(
    ICurrentUserService currentUserService,
    IUserRepository userRepository,
    IUserMediaService userMediaService,
    ILogger<UpdateProfileHandler> logger
) : ICommandHandler<UpdateProfileCommand, Result<UpdateProfileResult>> {
    public async ValueTask<Result<UpdateProfileResult>> Handle(
        UpdateProfileCommand command, 
        CancellationToken cancellationToken
    ) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        // update fields that can be updated with single database call.
        if (command.DisplayName.HasValue || 
            command.Pronouns.HasValue || 
            command.Biography.HasValue || 
            command.ManualPresenceStatus.HasValue
        ) {
            bool success = await userRepository
                .AsQueryable()
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(builder => {
                    if (command.DisplayName.HasValue) {
                        builder.SetProperty(u => u.DisplayName, command.DisplayName.Value.Trim());
                    }

                    if (command.Pronouns.HasValue) {
                        builder.SetProperty(u => u.Pronouns, string.IsNullOrWhiteSpace(command.Pronouns.Value) ? null : command.Pronouns.Value.Trim());
                    }

                    if (command.Biography.HasValue) {
                        builder.SetProperty(u => u.Biography, string.IsNullOrWhiteSpace(command.Biography.Value) ? null : command.Biography.Value.Trim());
                    }

                    if (command.ManualPresenceStatus.HasValue) {
                        builder.SetProperty(u => u.ManualPresenceStatus, command.ManualPresenceStatus.Value);
                    }
                }, cancellationToken) == 1;
            
            if (!success) {
                return Errors.ResourceNotFound("User", [
                    new(nameof(ApplicationUser.Id), userId.ToString()),
                ]);
            }
        }

        Optional<int?> avatarVersion = default, bannerVersion = default;

        // process avatar
        if (command.Avatar.HasValue) {
            // create a backup in case database update throws error
            // backup functions might potentially return FileNotExists error, but it's fine since delete backup
            // always return NoContent (Success).
            await userMediaService.BackupAvatar(userId, cancellationToken);

            if (command.Avatar.Value is { } avatarStream) {
                var uploadResult = await userMediaService.UploadAvatar(userId, avatarStream, cancellationToken);
            
                if (uploadResult.IsSuccess) {
                    try {
                        avatarVersion = await userRepository.IncrementAvatarVersion(userId, cancellationToken);
                    } catch (Exception e) {
                        logger.LogError(e, "Exception thrown while updating avatar version of user {id}.", userId);
                        await userMediaService.RestoreAvatar(userId, CancellationToken.None);
                    }
                } else {
                    await userMediaService.DeleteAvatarBackup(userId, CancellationToken.None);
                }
            } else {
                await userMediaService.DeleteAvatar(userId, cancellationToken);

                try {
                    await userRepository.DeleteAvatarVersion(userId, cancellationToken);
                } catch (Exception e) {
                    logger.LogError(e, "Exception thrown while deleting avatar version of user {id}.", userId);
                    await userMediaService.RestoreAvatar(userId, CancellationToken.None);
                }
            
                avatarVersion = new(null);
            }
        }
        
        // process banner
        if (command.Banner.HasValue) {
            // create a backup in case database update throws error
            // backup functions might potentially return FileNotExists error, but it's fine since delete backup
            // always return NoContent (Success).
            await userMediaService.BackupBanner(userId, cancellationToken);

            if (command.Banner.Value is { } bannerStream) {
                var uploadResult = await userMediaService.UploadBanner(userId, bannerStream, cancellationToken);
            
                if (uploadResult.IsSuccess) {
                    try {
                        bannerVersion = await userRepository.IncrementBannerVersion(userId, cancellationToken);
                    } catch (Exception e) {
                        logger.LogError(e, "Exception thrown while updating banner version of user {id}.", userId);
                        await userMediaService.RestoreBanner(userId, CancellationToken.None);
                    }
                } else {
                    await userMediaService.DeleteBannerBackup(userId, CancellationToken.None);
                }
            } else {
                await userMediaService.DeleteBanner(userId, cancellationToken);

                try {
                    await userRepository.DeleteBannerVersion(userId, cancellationToken);
                } catch (Exception e) {
                    logger.LogError(e, "Exception thrown while deleting banner version of user {id}.", userId);
                    await userMediaService.RestoreBanner(userId, CancellationToken.None);
                }
            
                bannerVersion = new(null);
            }
        }

        return Result<UpdateProfileResult>.Success(new() {
            AvatarVersion = avatarVersion,
            BannerVersion = bannerVersion,
        });
    }
}
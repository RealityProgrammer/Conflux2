using Conflux.Application.Dto;
using Conflux.Domain;

namespace Conflux.Application.Services;

public interface IUserMediaService {
    Task<Result<MediaUploadResult>> UploadAvatar(Guid userId, Stream stream, CancellationToken cancellationToken = default);
    Task<Result> DeleteAvatar(Guid userId, CancellationToken cancellationToken = default);
    Task<Result> BackupAvatar(Guid userId, CancellationToken cancellationToken = default);
    Task<Result> RestoreAvatar(Guid userId, CancellationToken cancellationToken = default);
    Task<Result> DeleteAvatarBackup(Guid userId, CancellationToken cancellationToken = default);
    Task<Stream?> GetAvatarFileStream(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasAvatar(Guid userId, CancellationToken cancellationToken = default);
    
    Task<Result<MediaUploadResult>> UploadBanner(Guid userId, Stream stream, CancellationToken cancellationToken = default);
    Task<Result> DeleteBanner(Guid userId, CancellationToken cancellationToken = default);
    Task<Result> BackupBanner(Guid userId, CancellationToken cancellationToken = default);
    Task<Result> RestoreBanner(Guid userId, CancellationToken cancellationToken = default);
    Task<Result> DeleteBannerBackup(Guid userId, CancellationToken cancellationToken = default);
    Task<Stream?> GetBannerFileStream(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasBanner(Guid userId, CancellationToken cancellationToken = default);
    
    string GetAvatarPreSignedUrl(Guid userId, TimeSpan expireIn);
    string GetBannerPreSignedUrl(Guid userId, TimeSpan expireIn);
    
    Task Purge(Guid userId, CancellationToken cancellationToken = default);
    Task Purge(IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default);
}
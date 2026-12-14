using Conflux.Application.Dto;
using Conflux.Application.Features.Identity;
using Conflux.Application.Features.User;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.WebApi.Dto;
using Conflux.WebApi.Helpers;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Error = Conflux.Domain.Error;

namespace Conflux.WebApi.Controllers;

[ApiController, Route("api/users/me")]
public sealed class SessionUserController(
    ISender sender
) : ControllerBase {
    [HttpPost("avatar")]
    [Authorize(Policy = PolicyNames.EmailVerified)]
    public async Task<ActionResult<ApiResponse<int>>> UploadAvatar([FromForm] UploadAvatarRequest request) {
        await using var avatarStream = request.File.OpenReadStream();

        var result = await sender.Send(new UpdateProfileCommand(
            Domain.Optional<string>.Undefined,
            Domain.Optional<string?>.Undefined,
            Domain.Optional<string?>.Undefined,
            Domain.Optional<PresenceStatus>.Undefined,
            new(avatarStream),
            Domain.Optional<Stream?>.Undefined
        ));

        if (result.IsSuccess) {
            return Ok(new ApiResponse<int?>(result.Value!.AvatarVersion.Value!.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.NoUserFoundFromId) or nameof(Errors.ValidationErrorsOccurred) => BadRequest(new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPost("names")]
    [Authorize(Policy = PolicyNames.EmailVerified)]
    public async Task<ActionResult<ApiResponse>> SetNames([FromBody] SetNamesRequest request) {
        Result result = await sender.Send(new SetNamesCommand(
            request.UserName,
            request.DisplayName
        ));

        if (result.IsSuccess) {
            return Ok(new ApiResponse(Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.NoUserFoundFromId) => BadRequest(new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPost("lock-name")]
    [Authorize(Policy = PolicyNames.EmailVerified)]
    public async Task<ActionResult<ApiResponse>> LockInitialProfile() {
        if (!IdentityHelpers.TryExtractRefreshToken(Request.Cookies, out Guid userId, out Guid sessionId, out string refreshToken)) {
            return Unauthorized(new ApiResponse(Errors.InvalidRefreshToken()));
        }
        
        Result result = await sender.Send(new LockInitialProfileCommand());

        if (!result.IsSuccess) {
            return result.Error.Code switch {
                nameof(Errors.NoUserFoundFromId) => BadRequest(new ApiResponse(result.Error)),
                nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
                _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
            };
        }

        var refreshResult = await sender.Send(new RefreshCommand(refreshToken, userId, sessionId));

        if (!refreshResult.IsSuccess) {
            // we could return BadRequest user is not found, but it could be abused as a user query mechanism.
            return Unauthorized(new ApiResponse(Errors.InvalidCredentials()));
        }

        RefreshResult refreshValue = refreshResult.Value!;

        SetAccessTokenCookie(refreshValue.AccessToken, refreshValue.AccessTokenExpireAt);
        SetRefreshTokenCookie(userId, sessionId, refreshValue.RefreshToken, refreshValue.RefreshTokenExpireAt);

        return Ok(new ApiResponse(Error.None));
    }

    [HttpPatch("profile")]
    [Authorize(Policy = PolicyNames.EmailVerified)]
    public async Task<ActionResult<ApiResponse<UpdateProfileResult>>> UpdateProfile(
        [FromForm] UpdateProfileRequest request
    ) {
        await using var avatarStream = request.Avatar is { Type: FileOperationType.Set, File: { } avatarFile } ? avatarFile.OpenReadStream() : Stream.Null;
        await using var bannerStream = request.Banner is { Type: FileOperationType.Set, File: { } bannerFile } ? bannerFile.OpenReadStream() : Stream.Null;
        
        Domain.Optional<Stream?> avatarField = request.Avatar.Type switch {
            FileOperationType.Delete => new(null),
            FileOperationType.Set => ReferenceEquals(avatarStream, Stream.Null) ? default : new(avatarStream),
            _ => default,
        };

        Domain.Optional<Stream?> bannerField = request.Banner.Type switch {
            FileOperationType.Delete => new(null),
            FileOperationType.Set => ReferenceEquals(bannerStream, Stream.Null) ? default : new(bannerStream),
            _ => default,
        };

        var result = await sender.Send(new UpdateProfileCommand(
            request.DisplayName,
            request.Pronouns,
            request.Biography,
            request.ManualPresenceStatus,
            avatarField,
            bannerField
        ));

        if (result.IsSuccess) {
            return Ok(new ApiResponse<UpdateProfileResult>(result.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.ValidationErrorsOccurred) => BadRequest(new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpGet("deletion")]
    [Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
    public async Task<ActionResult<ApiResponse<AccountDeletionStatusDto>>> GetAccountDeletionStatus() {
        var result = await sender.Send(new QueryAccountDeletionStatus());

        if (result.IsSuccess) {
            return Ok(new ApiResponse<AccountDeletionStatusDto>(result.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.NoPendingAccountDeletion) => NotFound(new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpGet("emojis/entries")]
    [Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ServerEmojiGroupDto>>>> GetEmojiEntryGroups() {
        var result = await sender.Send(new QueryEmojiEntries());

        if (result.IsSuccess) {
            return Ok(new ApiResponse<IReadOnlyList<ServerEmojiGroupDto>>(result.Value!, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }
    
    private void SetAccessTokenCookie(string accessToken, DateTimeOffset expireAt) {
        var cookieOptions = new CookieOptions {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = expireAt,
        };

        Response.Cookies.Append("X-Access-Token", accessToken, cookieOptions);
    }

    private void SetRefreshTokenCookie(Guid userId, Guid sessionId, string refreshToken, DateTimeOffset expireAt) {
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userId}:{sessionId}:{refreshToken}"));

        var cookieOptions = new CookieOptions {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = expireAt,
        };

        Response.Cookies.Append("X-Refresh-Token", payload, cookieOptions);
    }

    public sealed record SetNamesRequest(
        string UserName,
        string DisplayName
    );

    public sealed record UploadAvatarRequest(IFormFile File);

    public sealed record UpdateProfileRequest(
        Domain.Optional<string> DisplayName,
        Domain.Optional<string?> Pronouns,
        Domain.Optional<string?> Biography,
        Domain.Optional<PresenceStatus> ManualPresenceStatus,
        AvatarOperationInput Avatar,
        AvatarOperationInput Banner
    );
}

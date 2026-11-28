using Conflux.Application.Dto;
using Conflux.Application.Features.Identity;
using Conflux.Application.Features.User;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.WebApi.Dto;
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
    [Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
    public async Task<ActionResult<ApiResponse<int>>> UploadAvatar([FromForm] UploadAvatarRequest request) {
        await using var avatarStream = request.File.OpenReadStream();

        var result = await sender.Send(new UpdateProfileCommand(
            default,
            default,
            default,
            default,
            new(avatarStream),
            default
        ));

        if (result.IsSuccess) {
            return Ok(new ApiResponse<int?>(result.Value!.AvatarVersion.Value!.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.NoUserFoundFromId) => BadRequest(new ApiResponse(result.Error)),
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
        Result result = await sender.Send(new LockInitialProfileCommand());

        if (result.IsSuccess) {
            return Ok(new ApiResponse(Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.NoUserFoundFromId) => BadRequest(new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPatch("profile")]
    [Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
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

    public sealed record SetNamesRequest(
        [Required(ErrorMessage = "Username is required."), StringLength(32, MinimumLength = 8, ErrorMessage = "Username must be between 8 and 32 characters.")]
        string UserName,

        [Required(ErrorMessage = "Display name is required."), StringLength(48, MinimumLength = 8, ErrorMessage = "Display name must be between 8 and 48 characters.")]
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

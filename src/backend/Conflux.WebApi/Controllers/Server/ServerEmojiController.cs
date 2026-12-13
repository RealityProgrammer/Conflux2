using Conflux.Application.Dto;
using Conflux.Application.Features.Server;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.WebApi.Attributes;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Error = Conflux.Domain.Error;

namespace Conflux.WebApi.Controllers.Server;

[ApiController, Route("api/communities/{serverId:guid}/emojis")]
[Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
public sealed class ServerEmojiController(
    ISender sender
) : ControllerBase {
    [HttpGet("entries")]
    public async Task<ActionResult<ApiResponse<List<EmojiEntryDto>>>> Get(Guid serverId) {
        var result = await sender.Send(new QueryEmojiEntries(serverId));

        return Ok(new ApiResponse<List<EmojiEntryDto>>(result, Error.None));
    }
    
    [HttpGet("management")]
    public async Task<ActionResult<ApiResponse<List<EmojiManagementDto>>>> GetForManagement(Guid serverId) {
        var result = await sender.Send(new QueryEmojisForManagement(serverId));

        if (result.IsSuccess) {
            return Ok(new ApiResponse<List<EmojiManagementDto>>(result.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }
    
    [HttpPost, Idempotent(30), ValidateAntiForgeryToken]
    public async Task<ActionResult<ApiResponse<EmojiDto>>> Create(Guid serverId, [FromForm] CreateEmojiRequest request) {
        await using var stream = request.Image.OpenReadStream();
        var result = await sender.Send(new CreateEmojiCommand(serverId, request.ShortCode, stream));

        if (result.IsSuccess) {
            return Created((string?)null, new ApiResponse<EmojiDto>(result.Value!, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.ResourceNotFound) or nameof(Errors.ServerEmojiLimit) or nameof(Errors.ValidationErrorsOccurred) => BadRequest(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }
    
    [HttpPost("delete"), ValidateAntiForgeryToken]
    public async Task<ActionResult<ApiResponse>> BulkDelete(
        Guid serverId, 
        [FromBody] BulkDeleteEmojiRequest request
    ) {
        var result = await sender.Send(new BulkDeleteEmojiCommand(serverId, request.Ids));

        if (result.IsSuccess) {
            return NoContent();
        }

        return result.Error.Code switch {
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    public sealed record CreateEmojiRequest(string ShortCode, IFormFile Image);
    public sealed record BulkDeleteEmojiRequest(List<Guid> Ids);
}
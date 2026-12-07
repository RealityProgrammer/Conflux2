using Conflux.Application.Enums;
using Conflux.Application.Features.Server;
using Conflux.Domain;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Collections.Frozen;
using Error = Conflux.Domain.Error;

namespace Conflux.WebApi.Controllers;

[ApiController, Route("api/invitations")]
[Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
public sealed class InvitationController(
    ISender sender
) : ControllerBase {
    [HttpPost]
    [EnableRateLimiting(PolicyNames.CreateServerInvitationLimiter)]
    public async Task<ActionResult<ApiResponse<string>>> CreateInvitation([FromBody] CreateInvitationRequest request) {
        var result = await sender.Send(new CreateServerInvitationCommand(
            request.ServerId!.Value, 
            request.MaxUses.GetValueOrDefault(1), 
            request.ExpireAfter.GetValueOrDefault(InvitationExpireAfter.FiveMinutes)
        ));
        
        if (result.IsSuccess) {
            return Created((Uri?)null, new ApiResponse<string>(result.Value, Error.None));
        }
        
        return result.Error.Code switch {
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            nameof(Errors.ValidationErrorsOccurred) => BadRequest(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPost("{invitationId}/join")]
    public async Task<ActionResult<ApiResponse>> JoinServerWithInvitation(string invitationId) {
        var result = await sender.Send(new JoinServerCommand(invitationId));

        if (result.IsSuccess) {
            return Ok();
        }

        var errorResponse = new ApiResponse(result.Error);

        return result.Error.Code switch {
            nameof(Errors.ResourceNotFound) => NotFound(errorResponse),
            nameof(Errors.ResourceExpired) => StatusCode(StatusCodes.Status410Gone, errorResponse),
            nameof(Errors.ResourceMaxUsed) => StatusCode(StatusCodes.Status410Gone, errorResponse),
            nameof(Errors.ResourceNoLongerValid) => StatusCode(StatusCodes.Status410Gone, errorResponse),
            nameof(Errors.AlreadyJoinedServer) => Conflict(errorResponse),
            _ => StatusCode(StatusCodes.Status500InternalServerError, errorResponse),
        };
    }

    public sealed record CreateInvitationRequest(
        [Required] Guid? ServerId,
        Domain.Optional<int?> MaxUses,
        Domain.Optional<InvitationExpireAfter> ExpireAfter
    );
}
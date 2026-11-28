using Conflux.Application.Dto;
using Conflux.Application.Features.Notification;
using Conflux.Domain;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Error = Conflux.Domain.Error;

namespace Conflux.WebApi.Controllers;

[ApiController, Route("/api/notifications")]
[Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
public sealed class NotificationController(
    ISender sender
) : ControllerBase { 
    [HttpGet("unread-counts")]
    public async Task<ActionResult<ApiResponse<UnreadNotificationCounts>>> GetUnreadNotificationsCount() {
        var result = await sender.Send(new QueryUnreadNotificationCounts());

        if (result.IsSuccess) {
            return Ok(new ApiResponse<UnreadNotificationCounts>(result.Value!, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }
}

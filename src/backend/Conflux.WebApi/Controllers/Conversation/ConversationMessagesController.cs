using Conflux.Application.Dto;
using Conflux.Application.Enums;
using Conflux.Application.Features.Conversation;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.WebApi.Attributes;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Error = Conflux.Domain.Error;

namespace Conflux.WebApi.Controllers.Conversation;

[ApiController, Route("api/conversations/{conversationId:guid}/messages")]
[Authorize(Policy = PolicyNames.EmailVerified), Authorize(Policy = PolicyNames.UserProfileSetup)]
public sealed class ConversationMessagesController(
    ISender sender
) : ControllerBase {
    [HttpPost, Idempotent(30), ValidateAntiForgeryToken]
    public async Task<ActionResult<ApiResponse<TimelineMessageDto>>> SendMessage(
        Guid conversationId,
        [FromForm] SendMessageRequest request,
        CancellationToken cancellationToken
    ) {
        if (request.Body.AsSpan().Trim().IsEmpty && request.Attachments is { Count: 0 }) {
            return BadRequest(new ApiResponse(Errors.EmptyMessageContent()));
        }

        UploadFile[] attachments;

        if (request.Attachments is { Count: > 0 }) {
            attachments = new UploadFile[request.Attachments.Count];

            for (int i = 0; i < attachments.Length; i++) {
                try {
                    attachments[i] = new(request.Attachments[i].FileName, request.Attachments[i].OpenReadStream());
                }
                catch {
                    foreach (var attachment in attachments) {
                        if (attachment.Stream != null!) {
                            await attachment.Stream.DisposeAsync();
                        }
                    }

                    return StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(Errors.OperationFailure("open attachment stream")));
                }
            }
        } else {
            attachments = [];
        }

        try {
            var result = await sender.Send(new SendMessageCommand(
                conversationId,
                request.Body,
                attachments,
                request.ReplyToId
            ), cancellationToken);

            if (result.IsSuccess) {
                return Ok(new ApiResponse<TimelineMessageDto>(result.Value, Error.None));
            }

            return result.Error.Code switch {
                nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
                nameof(Errors.RequireNonDeletingAccount) or nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
                nameof(Errors.ValidationErrorsOccurred) => BadRequest(new ApiResponse(result.Error)),
                nameof(Errors.AttachmentUploadFailure) => StatusCode(StatusCodes.Status502BadGateway, new ApiResponse(result.Error)),
                nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
                _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(Errors.UnexpectedError())),
            };
        } finally {
            foreach (var stream in attachments) {
                await stream.Stream.DisposeAsync();
            }
        }
    }

    [HttpPatch("{messageId:guid}"), ValidateAntiForgeryToken]
    public async Task<ActionResult<ApiResponse<EditedMessageDto>>> EditMessage(
        Guid conversationId,
        Guid messageId,
        [FromForm] EditMessageRequest request,
        CancellationToken cancellationToken
    ) {
        UploadFile[] addAttachmentFiles;

        if (request.AddAttachments is { HasValue: true, Value: { } addAttachments, Value.Count: > 0 }) {
            addAttachmentFiles = new UploadFile[addAttachments.Count];

            for (int i = 0; i < addAttachmentFiles.Length; i++) {
                try {
                    addAttachmentFiles[i] = new(addAttachments[i].FileName, addAttachments[i].OpenReadStream());
                }
                catch {
                    foreach (var attachment in addAttachmentFiles) {
                        if (attachment.Stream != null!) {
                            await attachment.Stream.DisposeAsync();
                        }
                    }

                    return StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(Errors.OperationFailure("open attachment stream")));
                }
            }
        } else {
            addAttachmentFiles = [];
        }

        var result = await sender.Send(new EditMessageCommand(
            conversationId,
            messageId,
            request.Body,
            request.RemoveAttachmentIds.GetValueOrDefault([]),
            addAttachmentFiles
        ), cancellationToken);

        if (result.IsSuccess) {
            return Ok(new ApiResponse<EditedMessageDto>(result.Value!, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            nameof(Errors.ValidationErrorsOccurred) => BadRequest(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpDelete("{messageId:guid}"), ValidateAntiForgeryToken]
    public async Task<ActionResult> DeleteMessage(Guid conversationId, Guid messageId) {
        Result result = await sender.Send(new DeleteMessageCommand(conversationId, messageId));

        if (result.IsSuccess) {
            return NoContent();
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<TimelineMessagePage>>> GetMessages(
        Guid conversationId,
        [FromQuery(Name = "direction")] MessageLoadDirection direction,
        [FromQuery(Name = "cursor")] Guid? cursorMessageId,
        [FromQuery(Name = "count")] int? count,
        CancellationToken cancellationToken
    ) {
        var result = await sender.Send(
            new QueryTimelineMessages(conversationId, direction, cursorMessageId, count == null ? 50 : int.Clamp(count.Value, 1, 50)),
            cancellationToken
        );

        if (result.IsSuccess) {
            return Ok(new ApiResponse<TimelineMessagePage>(result.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPost("search"), IgnoreAntiforgeryToken]
    public async Task<ActionResult<ApiResponse<MessageSearchPage>>> SearchMessage(
        Guid conversationId,
        [FromBody] SearchMessageRequest request,
        CancellationToken cancellationToken
    ) {
        var result = await sender.Send(new SearchMessage(conversationId, request.Content, request.SenderIds, request.StartDateTime, request.EndDateTime, request.PinFilter, request.BeforeCursor), cancellationToken);

        if (result.IsSuccess) {
            return Ok(new ApiResponse<MessageSearchPage>(result.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPost("{messageId:guid}/pin"), Idempotent(15), ValidateAntiForgeryToken]
    public async Task<ActionResult<ApiResponse<TimelineMessageDto>>> PinMessage(
        Guid conversationId,
        Guid messageId
    ) {
        var result = await sender.Send(new PinMessageCommand(conversationId, messageId, MessagePinAction.Pin));

        if (result.IsSuccess) {
            return Ok(new ApiResponse<TimelineMessageDto>(result.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPost("{messageId:guid}/unpin"), Idempotent(15), ValidateAntiForgeryToken]
    public async Task<ActionResult<ApiResponse<TimelineMessageDto>>> UnpinMessage(
        Guid conversationId,
        Guid messageId
    ) {
        var result = await sender.Send(new PinMessageCommand(conversationId, messageId, MessagePinAction.Unpin));

        if (result.IsSuccess) {
            return Ok(new ApiResponse<TimelineMessageDto>(result.Value, Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    [HttpPost("{messageId:guid}/reactions"), Idempotent(10), ValidateAntiForgeryToken]
    public async Task<ActionResult<ApiResponse>> SetReaction(
        Guid conversationId,
        Guid messageId,
        [FromBody] ReactionRequest request
    ) {
        var result = await sender.Send(new ToggleReactionCommand(conversationId, messageId, request.ReactionKey, request.Action));

        if (result.IsSuccess) {
            return Ok(new ApiResponse(Error.None));
        }

        return result.Error.Code switch {
            nameof(Errors.RequireNonDeletingAccount) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.InvalidIdentifier) => Unauthorized(new ApiResponse(result.Error)),
            nameof(Errors.Forbidden) => StatusCode(StatusCodes.Status403Forbidden, new ApiResponse(result.Error)),
            nameof(Errors.ResourceNotFound) => NotFound(new ApiResponse(result.Error)),
            nameof(Errors.MessageUniqueReactionLimit) or nameof(Errors.ValidationErrorsOccurred) => BadRequest(new ApiResponse(result.Error)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new ApiResponse(result.Error)),
        };
    }

    public sealed record SendMessageRequest(
        string? Body,
        IFormFileCollection? Attachments,
        Guid? ReplyToId
    );

    public sealed record EditMessageRequest(
        Domain.Optional<string?> Body,
        Domain.Optional<IFormFileCollection> AddAttachments,
        Domain.Optional<IReadOnlyCollection<Guid>> RemoveAttachmentIds
    );

    public sealed record SearchMessageRequest(
        string? Content,
        List<Guid>? SenderIds,
        DateTimeOffset? StartDateTime,
        DateTimeOffset? EndDateTime,
        MessagePinFilter PinFilter,
        Guid? BeforeCursor
    );

    public sealed record ReactionRequest(string ReactionKey, ReactionAction Action);
}

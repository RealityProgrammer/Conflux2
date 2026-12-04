using Conflux.Application.Enums;
using Conflux.Application.Features.Notification;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conflux.Application.Features.Conversation;

public sealed record PinMessageCommand(
    Guid ConversationId, 
    Guid MessageId,
    MessagePinAction Action
) : ICommand<Result<TimelineMessageDto>>, IConversationCommand;

public sealed class PinMessageCommandValidator : AbstractValidator<PinMessageCommand> {
    public PinMessageCommandValidator() {
        RuleFor(c => c.Action)
            .IsInEnum()
            .WithMessage(ValidationMessages.EnumUndefinedValue);
    }
}

public sealed record MessagePinnedNotification(Guid ConversationId, Guid MessageId) : INotification;
public sealed record MessageUnpinnedNotification(Guid ConversationId, Guid MessageId) : INotification;

internal sealed class PinMessageHandler(
    ICurrentUserService currentUserService,
    IConversationRepository conversationRepository,
    IMessageRepository messageRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    IConversationParticipantsProvider conversationParticipantsProvider,
    IConversationAuthorizeService conversationAuthorizeService,
    TimeProvider timeProvider,
    IPublisher publisher,
    ILogger<PinMessageHandler> logger
) : ICommandHandler<PinMessageCommand, Result<TimelineMessageDto>> {
    public async ValueTask<Result<TimelineMessageDto>> Handle(PinMessageCommand command, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        Guid conversationId = command.ConversationId;
        Guid messageId = command.MessageId;
        MessagePinAction action = command.Action;
        
        Result authorizeResult = await conversationAuthorizeService.CanPinMessage(userId, conversationId, cancellationToken);
        if (!authorizeResult.IsSuccess) {
            return authorizeResult.Error;
        }
        
        Message message;

        var conversationInfo = await conversationRepository
            .AsQueryable()
            .Where(c => c.Id == conversationId)
            .Select(c => new { c.Id, c.Type })
            .FirstOrDefaultAsync(cancellationToken);

        if (conversationInfo == null) {
            return Errors.ResourceNotFound("Conversation", [new("Id", conversationId.ToString())]);
        }

        DateTimeOffset utcNow = timeProvider.GetUtcNow();
        await unitOfWork.BeginTransactionAsync(cancellationToken);

        try {
            bool changed = await messageRepository.UpdatePinTime(
                conversationId, 
                messageId, 
                action == MessagePinAction.Pin ? utcNow : null, 
                cancellationToken
            );
            
            if (!changed) {
                await unitOfWork.RollbackAsync(cancellationToken);
                
                return Errors.ResourceNotFound("Message", [
                    new(nameof(Message.ConversationId), conversationId.ToString()),
                    new(nameof(Message.Id), messageId.ToString()),
                    new(nameof(Message.Type), nameof(MessageType.Message)),
                ]);
            }

            message = new() {
                Type = action == MessagePinAction.Pin ?  MessageType.Pin : MessageType.Unpin,
                ConversationId = conversationId,
                SenderUserId = userId,
            };

            messageRepository.Add(message);

            await conversationRepository.UpdateLatestMessageTime(conversationId, utcNow, cancellationToken);
            
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        } catch (OperationCanceledException) {
            await unitOfWork.RollbackAsync(cancellationToken);
            throw;
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while pinning message.");
            await unitOfWork.RollbackAsync(cancellationToken);
            
            return Errors.OperationFailure(action == MessagePinAction.Pin ? "pin message" : "unpin message");
        }

        TimelineMessageDto messageDto = new(
            message.Id,
            message.Type,
            await userRepository
                .AsQueryable()
                .Where(s => s.Id == message.SenderUserId)
                .Select(u => new TimelineMessageSenderDto(u.Id, u.DisplayName, u.AvatarVersion))
                .FirstOrDefaultAsync(CancellationToken.None),
            null,
            null,
            null,
            null,
            message.CreatedAt,
            null,
            message.ConversationId,
            false,
            null,
            null
        );

        await publisher.Publish(new MessageReceivedNotification(messageDto), CancellationToken.None);

        if (action == MessagePinAction.Pin) {
            await publisher.Publish(new MessagePinnedNotification(conversationId, messageId), CancellationToken.None);
        } else {
            await publisher.Publish(new MessageUnpinnedNotification(conversationId, messageId), CancellationToken.None);
        }
        
        // publish a conversation updated if conversation is type Direct
        if (conversationInfo.Type == ConversationType.Direct) {
            IReadOnlyCollection<Guid> directConversationParticipantIds = 
                await conversationParticipantsProvider.GetDirectConversationParticipantIds(conversationId, CancellationToken.None);

            await publisher.Publish(new DirectConversationUpdatedNotification(conversationId, directConversationParticipantIds), CancellationToken.None);
        }
        
        return Result<TimelineMessageDto>.Success(messageDto);
    }
}
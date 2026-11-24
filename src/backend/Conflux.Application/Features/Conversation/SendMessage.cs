using Conflux.Application.Dto;
using Conflux.Application.Helpers;
using Conflux.Application.Options;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Facet.Extensions;
using Humanizer;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Conflux.Application.Features.Conversation;

public sealed record SendMessageCommand(
    Guid ConversationId,
    string? Body,
    IReadOnlyList<UploadFile> Attachments,
    Guid? ReplyToId
) : ICommand<Result<TimelineMessageDto>>, IConversationCommand;

[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
public sealed class SendMessageCommandValidator : AbstractValidator<SendMessageCommand> {
    public SendMessageCommandValidator(IOptions<MediaOptions> mediaOptions) {
        var options = mediaOptions.Value;
        
        RuleFor(c => c.Body)
            .MaximumLength(4000)
            .WithMessage(ValidationMessages.StringMaxLength);

        RuleFor(c => c.Attachments)
            .Must(attachments => attachments.Count <= Message.MaximumAttachmentsCount)
            .WithMessage(string.Format(ValidationMessages.MessageMaximumAttachmentsCount, Message.MaximumAttachmentsCount));

        RuleForEach(c => c.Attachments)
            .Must(attachment => attachment.Stream.Length <= options.MaxMessageAttachmentSize)
            .WithMessage($"Attachment {{CollectionIndex}} is larger than allowed size, maximum is {options.MaxMessageAttachmentSize.Bytes().Megabytes}MB ({options.MaxMessageAttachmentSize} bytes).");
        
        RuleFor(c => c)
            .Must(c => !string.IsNullOrWhiteSpace(c.Body) || c.Attachments is { Count: > 0 })
            .WithName(nameof(SendMessageCommand.Body))
            .WithMessage("Message must contain text or at least one attachment.");
    }
}

public sealed record MessageReceivedNotification(
    Guid ConversationId, 
    TimelineMessageDto Message
) : INotification;

public sealed record MentioningNotification(
    MentionMessageSource Source,
    IReadOnlySet<Guid> MentioningUserIds
) : INotification;

public sealed partial class SendMessageHandler(
    ICurrentUserService currentUserService,
    IUserRepository userRepository,
    IMessageRepository messageRepository,
    IConversationRepository conversationRepository,
    IConversationParticipantsProvider conversationParticipantsProvider,
    IConversationAuthorizeService conversationAuthorizeService,
    IEmojiRepository emojiRepository,
    IUnitOfWork unitOfWork,
    IPublisher publisher,
    TimeProvider timeProvider,
    IMessageMediaService messageMediaService,
    ILogger<SendMessageHandler> logger
) : ICommandHandler<SendMessageCommand, Result<TimelineMessageDto>> {
    public async ValueTask<Result<TimelineMessageDto>> Handle(SendMessageCommand command, CancellationToken cancellationToken) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }
        
        Guid conversationId = command.ConversationId;
        
        Domain.Entities.Conversation? conversation = await conversationRepository
            .AsQueryable()
            .Where(c => c.Id == conversationId)
            .FirstOrDefaultAsync(cancellationToken);

        if (conversation == null) {
            return Errors.ResourceNotFound("Conversation", [new("Id", conversationId.ToString())]);
        }

        if (!await conversationAuthorizeService.CanSendMessage(userId, conversationId, cancellationToken)) {
            return Errors.Forbidden("You are not allowed to send message in this conversation.");
        }

        string? trimmedBody = command.Body?.Trim();

        // parse the Markdown document here since we going to use it for both validation and extract mentioning.
        MarkdownDocument? markdownDocument = null;

        if (!string.IsNullOrEmpty(trimmedBody)) {
            markdownDocument = Markdown.Parse(trimmedBody);

            var emojiIds = MarkdownHelpers.ExtractEmojiIds(markdownDocument);
            
            // ensure that user is allowed to use the emoji (user is member of the server contains the emoji).
            var accessibleEmojisCount = await emojiRepository.CountAccessibleEmojis(emojiIds, userId, cancellationToken);
            
            if (emojiIds.Count != accessibleEmojisCount) {
                return Errors.Forbidden("The message contains one or more emoji that you are not allowed to use.");
            }
        }

        var utcNow = timeProvider.GetUtcNow();

        // create and update
        Message message = new() {
            Body = trimmedBody,
            SenderUserId = userId,
            Conversation = conversation,
            ReplyToId = command.ReplyToId,
        };
        
        messageRepository.Add(message);
        conversation.LatestMessageAt = utcNow;
        
        // upload attachments
        var uploadResults = await messageMediaService.UploadAttachments(command.Attachments, cancellationToken);

        if (!uploadResults.IsSuccess) {
            return uploadResults.Error;
        }

        AttachmentUploadResult[] attachmentUploadResults = uploadResults.Value!;

        // add MediaItem objects
        message.Attachments = attachmentUploadResults.Length == 0 ? Array.Empty<MediaItem>() : new List<MediaItem>();

        for (int i = 0; i < attachmentUploadResults.Length; i++) {
            message.Attachments.Add(new() {
                Id = attachmentUploadResults[i].Id,
                Type = MediaItemType.MessageAttachment,
                FileName = attachmentUploadResults[i].FileName,
                ContentType = attachmentUploadResults[i].Format.MediaType,
                Version = 0,
                Order = (short)i,
            });
        }
        
        try {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        } catch (OperationCanceledException) {
            await messageMediaService.DeleteAttachments([..attachmentUploadResults.Select(a => a.Id)], CancellationToken.None);
            throw;
        } catch (Exception e) {
            await messageMediaService.DeleteAttachments([..attachmentUploadResults.Select(a => a.Id)], cancellationToken);
            logger.LogError(e, "Exception thrown while saving message to database.");
            return Errors.OperationFailure("send message.");
        }

        // publish message received notification
        TimelineMessageDto messageDto = new(
            message.Id,
            message.Type,
            await userRepository
                .AsQueryable()
                .Where(u => u.Id == message.SenderUserId)
                .Select(u => new TimelineMessageSenderDto(u.Id, u.DisplayName, u.AvatarVersion))
                .FirstOrDefaultAsync(CancellationToken.None),
            message.Body,
            [..message.Attachments.SelectFacets<MediaItem, MessageAttachmentDto>()],
            message.ReplyToId == null ? null : await messageRepository
                .AsQueryable()
                .Where(m => m.Id == message.ReplyToId)
                .Select(m => new TimelineMessageReplyDto(m.Id, new(m.Sender!.Id, m.Sender!.DisplayName, m.Sender!.AvatarVersion), m.Body, m.Attachments.Count))
                .SingleOrDefaultAsync(CancellationToken.None),
            message.Properties,
            message.CreatedAt,
            message.UpdatedAt,
            message.ConversationId,
            false,
            null,
            null
        );
            
        await publisher.Publish(
            new MessageReceivedNotification(conversationId, messageDto), 
            CancellationToken.None
        );
        
        // publish mentioning notification
        // check regex isMatch to quickly discard any message that doesn't have any mentioning token
        if (markdownDocument != null && MarkdownHelpers.MentionUserRegex.IsMatch(message.Body!)) {
            await PublishMentionNotification(
                conversation.Type,
                conversationId, 
                message.Id, 
                markdownDocument,
                userId
            );
        }
        
        // update direct conversation
        if (conversation.Type == ConversationType.Direct) {
            IReadOnlyCollection<Guid> directConversationParticipantIds = 
                await conversationParticipantsProvider.GetDirectConversationParticipantIds(conversationId, CancellationToken.None);
            
            await publisher.Publish(
                new DirectConversationUpdatedNotification(conversationId, directConversationParticipantIds), 
                CancellationToken.None
            );
        }

        return Result<TimelineMessageDto>.Success(messageDto);
    }

    private async Task PublishMentionNotification(
        ConversationType conversationType, 
        Guid conversationId, 
        Guid messageId,
        MarkdownDocument markdownDocument,
        Guid messageSenderId
    ) {
        var mentionedUserIds = MarkdownHelpers.ExtractMentionUserIds(markdownDocument);
        mentionedUserIds.Remove(messageSenderId);   // prevent self-pinging

        if (mentionedUserIds.Count > 0) {
            MentionMessageSource? mentionSource;
            HashSet<Guid>? filteredUserIds;
            
            // get mentioning source and remove all unmentionable users:
            // - for non-server, only allow participants
            // - for server, only allow user members

            switch (conversationType) {
                case ConversationType.Direct:
                    mentionSource = new(new MentionFromDm(conversationId, messageSenderId), messageId);

                    var queryable = conversationRepository
                        .AsQueryable()
                        .Where(c => c.Id == conversationId)
                        .SelectMany(c => c.Participants.Select(p => p.User))
                        .Where(u => mentionedUserIds.Contains(u.Id))
                        .ToListAsync();
                    GC.KeepAlive(queryable);
                    
                    filteredUserIds = await conversationRepository
                        .AsQueryable()
                        .Where(c => c.Id == conversationId)
                        .SelectMany(c => c.Participants.Select(p => p.User))
                        .Where(u => mentionedUserIds.Contains(u.Id))
                        .Select(u => u.Id)
                        .ToHashSetAsync();
                    break;
                
                case ConversationType.Server:
                    var channelIds = await conversationRepository
                        .AsQueryable()
                        .Where(c => c.Id == conversationId)
                        .Include(c => c.Channel)
                        .Select(c => new {
                            c.Channel!.Id,
                            c.Channel.CommunityServerId,
                        })
                        .SingleAsync();

                    mentionSource = new(new MentionFromServer(conversationId, channelIds.CommunityServerId, channelIds.Id), messageId);
                    filteredUserIds = await conversationRepository
                        .AsQueryable()
                        .Where(c => c.Id == conversationId)
                        .SelectMany(c => c.Channel!.CommunityServer.Members.Select(m => m.User))
                        .Where(u => mentionedUserIds.Contains(u.Id))
                        .Select(u => u.Id)
                        .ToHashSetAsync();
                    break;
                
                default:
                    mentionSource = null;
                    filteredUserIds = null;
                    break;
            }

            if (filteredUserIds is { Count: > 0 } && mentionSource != null) {
                await publisher.Publish(new MentioningNotification(
                    mentionSource,
                    filteredUserIds
                ));
            }
        }
    }
}

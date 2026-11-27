using Conflux.Application.Dto;
using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Conflux.TestCommon;
using Mediator;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;

namespace Conflux.UnitTests.Features.Conversation.EditMessage;

[Category(nameof(EditMessage)), CategoryPrefixDisplayName]
public sealed class LogicTests {
    [Test]
    public async Task Logic_UnauthorizedConversationAccess_ReturnsExpectedResult() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());

        var conversationAuthorizeService = CreateAuthorizeService(false);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            Guid.Empty,
            "hello",
            [],
            []
        );
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_MessageIdNotFound_ReturnExpectedResult() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = Guid.NewGuid(),
                    Body = "initial message",
                    SenderUserId = Guid.NewGuid(),
                },
            }.AsAsyncQueryable());

        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            Guid.NewGuid(),
            "updated message",
            [],
            []
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        result.Error.Message.Should().Contain("Message");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_MismatchSenderId_ReturnsExpectedResult() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = Guid.NewGuid(),
                },
            }.AsAsyncQueryable());

        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            "updated message",
            [],
            []
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
        result.Error.Message.Should().Contain("other user");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_NonExistenceAttachmentIdInRemoveAttachmentsId_ReturnsExpectedResult() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = userId,
                    Attachments = [
                        new() {
                            Id = Guid.NewGuid(),
                            Type = MediaItemType.MessageAttachment,
                            ContentType = "image/png",
                            Order = 0,
                        },
                    ],
                },
            }.AsAsyncQueryable());

        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            "updated message",
            [Guid.Empty],
            []
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var kvp = result.Error.Details.Should().BeAssignableTo<Dictionary<string, string[]>>()
            .Which.Should().ContainSingle().Which;

        kvp.Key.Should().Be(nameof(EditMessageCommand.RemoveAttachmentIds));
            
        kvp.Value.Should().ContainSingle()
            .Which.Should().Contain("do not belong");
        
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    // no need to test the case where message original has 0 attachment, and addAttachments have 5 elements
    // because validator tests handle that. Only test current - remove + add larger than allowance.
    
    [Test]
    public async Task Logic_FinalAttachmentsCountLargerThanMaximumAllowance_ReturnsExpectedResult() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        Guid attachment1Id = Guid.NewGuid();
        Guid attachment2Id = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = userId,
                    Attachments = [
                        new() {
                            Id = attachment1Id,
                            Type = MediaItemType.MessageAttachment,
                            ContentType = "image/png",
                            Order = 0,
                        },
                        new() {
                            Id = attachment2Id,
                            Type = MediaItemType.MessageAttachment,
                            ContentType = "image/png",
                            Order = 1,
                        },
                    ],
                },
            }.AsAsyncQueryable());

        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            "updated message",
            [attachment1Id],    // originally 2 attachments, remove 1, remain 1
            // add 4 attachments, the final would be 5
            [
                new("file1", Substitute.For<Stream>()),
                new("file2", Substitute.For<Stream>()),
                new("file3", Substitute.For<Stream>()),
                new("file4", Substitute.For<Stream>()),
            ]
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var kvp = result.Error.Details.Should().BeAssignableTo<Dictionary<string, string[]>>()
            .Which.Should().ContainSingle().Which;

        kvp.Key.Should().Be(nameof(EditMessageCommand.AddAttachments));
            
        kvp.Value.Should().ContainSingle()
            .Which.Should().Contain("have more than");
        
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_NoBodyAndNoAttachments_ReturnsExpectedResult() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        Guid attachment1Id = Guid.NewGuid();
        Guid attachment2Id = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = userId,
                    Attachments = [
                        new() {
                            Id = attachment1Id,
                            Type = MediaItemType.MessageAttachment,
                            ContentType = "image/png",
                            Order = 0,
                        },
                        new() {
                            Id = attachment2Id,
                            Type = MediaItemType.MessageAttachment,
                            ContentType = "image/png",
                            Order = 1,
                        },
                    ],
                },
            }.AsAsyncQueryable());

        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            null,
            [attachment1Id, attachment2Id],
            []
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        result.Error.Details.Should().BeAssignableTo<Dictionary<string, string[]>>()
            .Which.Should().ContainKey(nameof(EditMessageCommand.Body))
            .WhoseValue.Should().ContainSingle()
            .Which.Should().Contain("no content");

        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_HasUnaccessibleEmoji_ReturnsExpectedResult() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = userId,
                },
            }.AsAsyncQueryable());
        
        var emojiRepository = Substitute.For<IEmojiRepository>();
        emojiRepository
            .CountAccessibleEmojis(Arg.Any<IReadOnlySet<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(0);
        
        var messageMediaService = Substitute.For<IMessageMediaService>();
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            emojiRepository: emojiRepository,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            "hello :eaa395a73-d41c-4b4d-8459-156cf2892a2f:",
            [],
            []
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
        result.Error.Message.Should().Contain("emoji");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_SaveChangesThrowException_DeleteUploadedAttachments() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = userId,
                },
            }.AsAsyncQueryable());
        
        var emojiRepository = Substitute.For<IEmojiRepository>();
        emojiRepository
            .CountAccessibleEmojis(Arg.Any<IReadOnlySet<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(0);
        
        var messageMediaService = Substitute.For<IMessageMediaService>();
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync().Throws(new Exception());

        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            emojiRepository: emojiRepository,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            "updated message",
            [],
            [
                new("file", Substitute.For<Stream>()),
            ]
        );
        
        await handler.Handle(command, CancellationToken.None);

        await messageMediaService.Received(1).UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>());
        await messageMediaService.Received(1).DeleteAttachments(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_SaveChangesCancelled_DeleteUploadedAttachments() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = userId,
                },
            }.AsAsyncQueryable());
        
        var emojiRepository = Substitute.For<IEmojiRepository>();
        emojiRepository
            .CountAccessibleEmojis(Arg.Any<IReadOnlySet<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(0);
        
        var messageMediaService = Substitute.For<IMessageMediaService>();
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync().Throws(new OperationCanceledException(new CancellationToken(true)));
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            emojiRepository: emojiRepository,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            "updated message",
            [],
            [
                new("file", Substitute.For<Stream>()),
            ]
        );
        
        Func<Task<Result>> act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<OperationCanceledException>();

        await messageMediaService.Received(1).UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>());
        await messageMediaService.Received(1).DeleteAttachments(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_EditSuccessful_PublishMessageEditedNotification() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    Body = "initial message",
                    SenderUserId = userId,
                },
            }.AsAsyncQueryable());
        
        var emojiRepository = Substitute.For<IEmojiRepository>();
        emojiRepository
            .CountAccessibleEmojis(Arg.Any<IReadOnlySet<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(0);
        
        var messageMediaService = Substitute.For<IMessageMediaService>();
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync().Returns(0);

        var publisher = Substitute.For<IPublisher>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            emojiRepository: emojiRepository,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork,
            publisher: publisher
        );
        
        var command = new EditMessageCommand(
            Guid.Empty,
            messageId,
            "updated message",
            [],
            []
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await publisher.Received(1).Publish(Arg.Any<MessageEditedNotification>(), Arg.Any<CancellationToken>());
    }

    private static IConversationAuthorizeService CreateAuthorizeService(bool passthrough) {
        var conversationAuthorizeService = Substitute.For<IConversationAuthorizeService>();
        
        conversationAuthorizeService
            .CanEditMessage(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(passthrough ? Result.Success() : Errors.Forbidden("Forbidden for testing purpose."));

        return conversationAuthorizeService;
    }
    
    private static EditMessageHandler CreateHandler(
        ICurrentUserService? currentUserService = null,
        IMessageRepository? messageRepository = null,
        IConversationAuthorizeService? conversationAuthorizeService = null,
        IMessageMediaService? messageMediaService = null,
        IEmojiRepository? emojiRepository = null,
        IUnitOfWork? unitOfWork = null,
        TimeProvider? timeProvider = null,
        IPublisher? publisher = null,
        ILogger<EditMessageHandler>? logger = null
    ) {
        return new(
            currentUserService ?? Substitute.For<ICurrentUserService>(),
            messageRepository ?? Substitute.For<IMessageRepository>(),
            conversationAuthorizeService ?? Substitute.For<IConversationAuthorizeService>(),
            messageMediaService ?? Substitute.For<IMessageMediaService>(),
            emojiRepository ?? Substitute.For<IEmojiRepository>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            timeProvider ?? TimeProvider.System,
            publisher ?? Substitute.For<IPublisher>(),
            logger ?? NullLogger<EditMessageHandler>.Instance
        );
    }
}
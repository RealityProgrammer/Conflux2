using Conflux.Application.Dto;
using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Conflux.TestCommon;
using FileSignatures.Formats;
using Mediator;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using ConfluxConversation = Conflux.Domain.Entities.Conversation;

namespace Conflux.UnitTests.Features.Conversation.SendMessage;

[Category(nameof(SendMessage)), CategoryPrefixDisplayName]
public sealed class LogicTests {
    [Test]
    public async Task Logic_NoConversation_NotInvokeSaveChanges() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        var conversationRepository = Substitute.For<IConversationRepository>();
        conversationRepository
            .AsQueryable()
            .Returns(Array.Empty<ConfluxConversation>().AsAsyncQueryable());
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            unitOfWork: unitOfWork
        );
        
        var command = new SendMessageCommand(
            Guid.NewGuid(),
            "hello",
            [],
            null
        );
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_UnauthorizedConversationAccess_NotInvokeSaveChanges() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());

        (ConfluxConversation conversation, IConversationRepository conversationRepository) = CreateSingleConversation();

        var conversationAuthorizeService = CreateAuthorizeService(false);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            conversationAuthorizeService: conversationAuthorizeService,
            unitOfWork: unitOfWork
        );
        
        var command = new SendMessageCommand(
            conversation.Id,
            "hello",
            [],
            null
        );
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_HasUnaccessibleEmoji_NotInvokeSaveChanges() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        (ConfluxConversation conversation, IConversationRepository conversationRepository) = CreateSingleConversation();

        var conversationAuthorizeService = CreateAuthorizeService(true);
        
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
            conversationRepository: conversationRepository,
            conversationAuthorizeService: conversationAuthorizeService,
            emojiRepository: emojiRepository,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork
        );
        
        var command = new SendMessageCommand(
            conversation.Id,
            "hello :eaa395a73-d41c-4b4d-8459-156cf2892a2f:",
            [],
            null
        );
        
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
        result.Error.Message.Should().Contain("emoji");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Logic_HasAttachments_InvokesUploadAttachments() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        (ConfluxConversation conversation, IConversationRepository conversationRepository) = CreateSingleConversation();
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        var messageMediaService = Substitute.For<IMessageMediaService>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            conversationAuthorizeService: conversationAuthorizeService,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork
        );
        
        var command = new SendMessageCommand(
            conversation.Id,
            "hello",
            [new("test", Substitute.For<Stream>())],
            null
        );
        
        await handler.Handle(command, CancellationToken.None);
        await messageMediaService.Received(1).UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_Attachments_DeleteUploadedWhenSaveChangesThrowsException() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        (ConfluxConversation conversation, IConversationRepository conversationRepository) = CreateSingleConversation();
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        var messageMediaService = Substitute.For<IMessageMediaService>();
        
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([
                new(Guid.NewGuid(), new Png(), "test"),
            ]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync().Throws(new Exception());
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            conversationAuthorizeService: conversationAuthorizeService,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork
        );
        
        var command = new SendMessageCommand(
            conversation.Id,
            "hello",
            [new("test", Substitute.For<Stream>())],
            null
        );
        
        await handler.Handle(command, CancellationToken.None);
        await messageMediaService.Received(1).UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>());
        await messageMediaService.Received(1).DeleteAttachments(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_Attachments_DeleteUploadedWhenSaveChangesUsesCancelledToken() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        (ConfluxConversation conversation, IConversationRepository conversationRepository) = CreateSingleConversation();
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        var messageMediaService = Substitute.For<IMessageMediaService>();
        
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([
                new(Guid.NewGuid(), new Png(), "test"),
            ]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync().Throws(new OperationCanceledException(new CancellationToken(true)));
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            conversationAuthorizeService: conversationAuthorizeService,
            messageMediaService: messageMediaService,
            unitOfWork: unitOfWork
        );
        
        var command = new SendMessageCommand(
            conversation.Id,
            "hello",
            [new("test", Substitute.For<Stream>())],
            null
        );

        Func<Task<Result>> act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<OperationCanceledException>();
        
        await messageMediaService.Received(1).UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>());
        await messageMediaService.Received(1).DeleteAttachments(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Logic_SuccessfulMessage_PublishMessageReceivedNotification() {
        (var user, var userRepository) = CreateSingleUser();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(user.Id);
        
        (ConfluxConversation conversation, IConversationRepository conversationRepository) = CreateSingleConversation();
        
        var conversationAuthorizeService = CreateAuthorizeService(true);
        
        var messageMediaService = Substitute.For<IMessageMediaService>();
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync().Returns(0);
        
        var publisher = Substitute.For<IPublisher>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            conversationAuthorizeService: conversationAuthorizeService,
            messageMediaService: messageMediaService,
            userRepository: userRepository,
            unitOfWork: unitOfWork,
            publisher: publisher
        );
        
        var command = new SendMessageCommand(
            conversation.Id,
            "hello",
            [],
            null
        );
        
        await handler.Handle(command, CancellationToken.None);
        
        await publisher.Received(1).Publish(Arg.Any<MessageReceivedNotification>(), Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_SuccessfulMessage_PublishMentioningNotification() {
        ApplicationUser user1 = new() {
            Id = Guid.NewGuid(),
            DisplayName = "TestUser1",
            UserName = "TestUser1",
        };
        
        ApplicationUser user2 = new() {
            Id = Guid.NewGuid(),
            DisplayName = "TestUser2",
            UserName = "TestUser2",
        };
        
        var userRepository = Substitute.For<IUserRepository>();
        userRepository
            .AsQueryable()
            .Returns(new[] { user1, user2 }.AsAsyncQueryable());
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(user1.Id);
        
        (ConfluxConversation conversation, IConversationRepository conversationRepository) = CreateSingleConversation(
            participants: [user1, user2]
        );
        
        var conversationAuthorizeService = CreateAuthorizeService(true);
        
        var messageMediaService = Substitute.For<IMessageMediaService>();
        messageMediaService
            .UploadAttachments(Arg.Any<IReadOnlyCollection<UploadFile>>(), Arg.Any<CancellationToken>())
            .Returns(Result<AttachmentUploadResult[]>.Success([]));
        
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync().Returns(0);
        
        var publisher = Substitute.For<IPublisher>();
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            conversationAuthorizeService: conversationAuthorizeService,
            messageMediaService: messageMediaService,
            userRepository: userRepository,
            unitOfWork: unitOfWork,
            publisher: publisher
        );
        
        var command = new SendMessageCommand(
            conversation.Id,
            $"hello :m{user2.Id}:",
            [],
            null
        );
        
        await handler.Handle(command, CancellationToken.None);
        
        await publisher.Received(1).Publish(Arg.Any<MentioningNotification>(), Arg.Any<CancellationToken>());
    }

    private static (ConfluxConversation Conversation, IConversationRepository Repository) CreateSingleConversation(
        ConversationType conversationType = ConversationType.Direct,
        IReadOnlyCollection<ApplicationUser>? participants = null
    ) {
        var conversationId = Guid.NewGuid();

        ConfluxConversation conversation = new() {
            Id = conversationId,
            Type = conversationType
        };
        conversation.Participants = participants == null ? [] : [
            ..participants.Select(u => new ConversationParticipant {
                ConversationId = conversationId,
                Conversation = conversation,
                UserId = u.Id,
                User = u,
            }),
        ];
        
        var conversationRepository = Substitute.For<IConversationRepository>();
        conversationRepository
            .AsQueryable()
            .Returns(new[] { conversation }.AsAsyncQueryable());
        
        return (conversation, conversationRepository);
    }

    private static (ApplicationUser User, IUserRepository Repository) CreateSingleUser() {
        ApplicationUser user = new() {
            Id = Guid.NewGuid(),
            DisplayName = "TestUser",
            UserName = "TestUser",
        };
        
        var userRepository = Substitute.For<IUserRepository>();
        userRepository
            .AsQueryable()
            .Returns(new[] { user }.AsAsyncQueryable());
        
        return (user, userRepository);
    }

    private static IConversationAuthorizeService CreateAuthorizeService(bool passthrough) {
        var conversationAuthorizeService = Substitute.For<IConversationAuthorizeService>();
        
        conversationAuthorizeService
            .CanSendMessage(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(passthrough);

        return conversationAuthorizeService;
    }

    private static SendMessageHandler CreateHandler(
        ICurrentUserService? currentUserService = null,
        IUserRepository? userRepository = null,
        IMessageRepository? messageRepository = null,
        IConversationRepository? conversationRepository = null,
        IConversationParticipantsProvider? participantsProvider = null,
        IConversationAuthorizeService? conversationAuthorizeService = null,
        IEmojiRepository? emojiRepository = null,
        IUnitOfWork? unitOfWork = null,
        IPublisher? publisher = null,
        TimeProvider? timeProvider = null,
        IMessageMediaService? messageMediaService = null,
        ILogger<SendMessageHandler>? logger = null
    ) {
        return new(
            currentUserService ?? Substitute.For<ICurrentUserService>(),
            userRepository ?? Substitute.For<IUserRepository>(),
            messageRepository ?? Substitute.For<IMessageRepository>(),
            conversationRepository ?? Substitute.For<IConversationRepository>(),
            participantsProvider ?? Substitute.For<IConversationParticipantsProvider>(),
            conversationAuthorizeService ?? Substitute.For<IConversationAuthorizeService>(),
            emojiRepository ?? Substitute.For<IEmojiRepository>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            publisher ?? Substitute.For<IPublisher>(),
            timeProvider ?? TimeProvider.System,
            messageMediaService ?? Substitute.For<IMessageMediaService>(),
            logger ?? NullLogger<SendMessageHandler>.Instance
        );
    }
}
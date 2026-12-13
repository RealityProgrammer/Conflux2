using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Repositories;
using Conflux.TestCommon;
using Mediator;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conflux.UnitTests.Features.Conversation.DeleteMessage;

public sealed class LogicTests {
    [Test]
    public async Task Logic_UnauthorizedConversationAccess_ReturnsExpectedResult() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());

        var conversationAuthorizeService = CreateAuthorizeService(false);
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService
        );

        var command = new DeleteMessageCommand(Guid.Empty, Guid.Empty);
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
    }
    
    [Test]
    public async Task Logic_NoMessage_ReturnsExpectedResult() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());

        var conversationAuthorizeService = CreateAuthorizeService(true);

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(Array.Empty<Message>().AsAsyncQueryable());
        
        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository
        );

        var command = new DeleteMessageCommand(Guid.Empty, Guid.Empty);
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        result.Error.Message.Should().Contain("Message");
    }

    [Test]
    public async Task Logic_MismatchSenderId_ReturnsExpectedResult() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid conversationId = Guid.NewGuid();
        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    ConversationId = conversationId,
                    Body = "initial message",
                    SenderUserId = Guid.NewGuid(),
                },
            }.AsAsyncQueryable());

        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository
        );

        var command = new DeleteMessageCommand(conversationId, messageId);
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
    }
    
    [Test]
    public async Task Logic_Successful_PublishMessageDeletedNotification() {
        var userId = Guid.NewGuid();
        
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(userId);
        
        var conversationAuthorizeService = CreateAuthorizeService(true);

        Guid conversationId = Guid.NewGuid();
        Guid messageId = Guid.NewGuid();

        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(new[] {
                new Message {
                    Id = messageId,
                    ConversationId = conversationId,
                    Body = "initial message",
                    SenderUserId = userId,
                },
            }.AsAsyncQueryable());
        
        messageRepository
            .UpdateDeletedAt(Arg.Any<Guid>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        
        var publisher = Substitute.For<IPublisher>();

        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService,
            messageRepository: messageRepository,
            publisher: publisher
        );

        var command = new DeleteMessageCommand(conversationId, messageId);
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeTrue();
        await publisher.Received(1).Publish(Arg.Any<MessageDeletedNotification>(), Arg.Any<CancellationToken>());
    }
    
    private static IConversationAuthorizeService CreateAuthorizeService(bool passthrough) {
        var conversationAuthorizeService = Substitute.For<IConversationAuthorizeService>();
        
        conversationAuthorizeService
            .CanDeleteMessage(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(passthrough ? Result.Success() : Errors.Forbidden("Forbidden for testing purpose."));

        return conversationAuthorizeService;
    }
    
    private static DeleteMessageHandler CreateHandler(
        ICurrentUserService? currentUserService = null,
        IMessageRepository? messageRepository = null,
        IConversationAuthorizeService? conversationAuthorizeService = null,
        TimeProvider? timeProvider = null,
        IPublisher? publisher = null,
        ILogger<DeleteMessageHandler>? logger = null
    ) {
        return new(
            currentUserService ?? Substitute.For<ICurrentUserService>(),
            messageRepository ?? Substitute.For<IMessageRepository>(),
            conversationAuthorizeService ?? Substitute.For<IConversationAuthorizeService>(),
            timeProvider ?? Substitute.For<TimeProvider>(),
            publisher ?? Substitute.For<IPublisher>(),
            logger ?? NullLogger<DeleteMessageHandler>.Instance
        );
    }
}
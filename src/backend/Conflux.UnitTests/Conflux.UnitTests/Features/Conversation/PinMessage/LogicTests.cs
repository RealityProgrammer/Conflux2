using Conflux.Application.Enums;
using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Repositories;
using Conflux.TestCommon;
using Mediator;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ConfluxConversation = Conflux.Domain.Entities.Conversation;

namespace Conflux.UnitTests.Features.Conversation.PinMessage;

[Category(nameof(PinMessage)), CategoryPrefixDisplayName]
public sealed class LogicTests {
    [Test]
    public async Task Logic_NoConversation_ReturnsExpectedResult() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        var conversationRepository = Substitute.For<IConversationRepository>();
        conversationRepository
            .AsQueryable()
            .Returns(Array.Empty<Domain.Entities.Conversation>().AsAsyncQueryable());
        
        var unitOfWork = Substitute.For<IUnitOfWork>();

        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            unitOfWork: unitOfWork
        );

        var command = new PinMessageCommand(Guid.Empty, Guid.Empty, MessagePinAction.Pin);
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        result.Error.Message.Should().Contain("Conversation");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task Logic_NoMessage_ReturnsExpectedResult() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());

        var conversation = new ConfluxConversation {
            Id = Guid.NewGuid(),
        };
        
        var conversationRepository = Substitute.For<IConversationRepository>();
        conversationRepository
            .AsQueryable()
            .Returns(new[] { conversation }.AsAsyncQueryable());
        
        var messageRepository = Substitute.For<IMessageRepository>();
        messageRepository
            .AsQueryable()
            .Returns(Enumerable.Empty<Message>().AsAsyncQueryable());
        
        var unitOfWork = Substitute.For<IUnitOfWork>();

        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationRepository: conversationRepository,
            messageRepository: messageRepository,
            unitOfWork: unitOfWork
        );

        var command = new PinMessageCommand(conversation.Id, Guid.Empty, MessagePinAction.Pin);
        
        var result = await handler.Handle(command, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        result.Error.Message.Should().Contain("Message");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static PinMessageHandler CreateHandler(
        ICurrentUserService? currentUserService = null,
        IConversationRepository? conversationRepository = null,
        IMessageRepository? messageRepository = null,
        IUserRepository? userRepository = null,
        IUnitOfWork? unitOfWork = null,
        IConversationParticipantsProvider? conversationParticipantsProvider = null,
        TimeProvider? timeProvider = null,
        IPublisher? publisher = null,
        ILogger<PinMessageHandler>? logger = null
    ) {
        return new(
            currentUserService ?? Substitute.For<ICurrentUserService>(),
            conversationRepository ?? Substitute.For<IConversationRepository>(),
            messageRepository ?? Substitute.For<IMessageRepository>(),
            userRepository ?? Substitute.For<IUserRepository>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            conversationParticipantsProvider ?? Substitute.For<IConversationParticipantsProvider>(),
            timeProvider ?? Substitute.For<TimeProvider>(),
            publisher ?? Substitute.For<IPublisher>(),
            logger ?? NullLogger<PinMessageHandler>.Instance
        );
    }
}
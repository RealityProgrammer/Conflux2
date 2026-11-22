using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.Domain.Repositories;
using Conflux.TestCommon;
using Mediator;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conflux.UnitTests.Conversation.SendMessage;

[Category(nameof(SendMessage)), CategoryPrefixDisplayName]
public sealed class LogicTests {
    [Test]
    public async Task Logic_NoConversation_NotInvokeSaveChanges() {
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
        
        var command = new SendMessageCommand(
            ConversationId: Guid.NewGuid(),
            Body: "hello",
            Attachments: [],
            ReplyToId: null
        );
        
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static SendMessageHandler CreateHandler(
        ICurrentUserService? currentUserService = null,
        IUserRepository? userRepository = null,
        IMessageRepository? messageRepository = null,
        IConversationRepository? conversationRepository = null,
        IConversationParticipantsProvider? participantsProvider = null,
        IConversationAuthorizeService? authorizeService = null,
        IUnitOfWork? unitOfWork = null,
        IPublisher? publisher = null,
        IEmojiValidationService? emojiValidationService = null,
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
            authorizeService ?? Substitute.For<IConversationAuthorizeService>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            publisher ?? Substitute.For<IPublisher>(),
            emojiValidationService ?? Substitute.For<IEmojiValidationService>(),
            timeProvider ?? TimeProvider.System,
            messageMediaService ?? Substitute.For<IMessageMediaService>(),
            logger ?? NullLogger<SendMessageHandler>.Instance
        );
    }
}
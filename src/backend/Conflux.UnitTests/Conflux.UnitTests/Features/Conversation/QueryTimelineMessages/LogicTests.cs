using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;

namespace Conflux.UnitTests.Features.Conversation.QueryTimelineMessages;

[Category(nameof(QueryTimelineMessages)), CategoryPrefixDisplayName]
public sealed class LogicTests {
    [Test]
    public async Task Logic_UnauthorizedConversationAccess_ReturnsExpectedResult() {
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.UserId.Returns(Guid.NewGuid());
        
        var conversationAuthorizeService = Substitute.For<IConversationAuthorizeService>();
        conversationAuthorizeService
            .CanReadMessage(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Errors.Forbidden("Forbidden for testing purpose."));

        var handler = CreateHandler(
            currentUserService: currentUserService,
            conversationAuthorizeService: conversationAuthorizeService
        );
        
        var query = new Application.Features.Conversation.QueryTimelineMessages(Guid.Empty, MessageLoadDirection.Latest, null, 0);
        
        var result = await handler.Handle(query, CancellationToken.None);
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.Forbidden));
    }

    private static QueryTimelineMessagesHandler CreateHandler(
        ICurrentUserService? currentUserService = null,
        IMessageRepository? messageRepository = null,
        IConversationAuthorizeService? conversationAuthorizeService = null
    ) {
        return new(
            currentUserService: currentUserService ?? Substitute.For<ICurrentUserService>(),
            messageRepository: messageRepository ?? Substitute.For<IMessageRepository>(),
            conversationAuthorizeService: conversationAuthorizeService ?? Substitute.For<IConversationAuthorizeService>()
        );
    }
}
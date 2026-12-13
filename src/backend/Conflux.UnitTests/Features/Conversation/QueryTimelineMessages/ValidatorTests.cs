using Conflux.Application.Features.Conversation;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Features.Conversation.QueryTimelineMessages;

[Category(nameof(QueryTimelineMessages)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly QueryTimelineMessagesValidator _validator  = new();

    [Test]
    public void Validate_UndefinedLoadDirection_Fails() {
        var query = new Application.Features.Conversation.QueryTimelineMessages(Guid.Empty, (MessageLoadDirection)int.MaxValue, null, 0);
        
        var result = _validator.Validate(query);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(query.LoadDirection));
    }
    
    [Test]
    public void Validate_NullCursorMessageIdForLatestLoadDirection_Succeeds() {
        var query = new Application.Features.Conversation.QueryTimelineMessages(Guid.Empty, MessageLoadDirection.Latest, null, 0);
        
        var result = _validator.Validate(query);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NonNullCursorMessageIdForLatestLoadDirection_Fails() {
        var query = new Application.Features.Conversation.QueryTimelineMessages(Guid.Empty, MessageLoadDirection.Latest, Guid.Empty, 0);
        
        var result = _validator.Validate(query);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(query.CursorMessageId));
    }
    
    [Test]
    public void Validate_NullCursorMessageIdForNonLatestLoadDirection_Fails() {
        var query = new Application.Features.Conversation.QueryTimelineMessages(Guid.Empty, MessageLoadDirection.Around, null, 0);
        
        var result = _validator.Validate(query);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(query.CursorMessageId));
    }
    
    [Test]
    public void Validate_NonNullCursorMessageIdForNonLatestLoadDirection_Succeeds() {
        var query = new Application.Features.Conversation.QueryTimelineMessages(Guid.Empty, MessageLoadDirection.Around, Guid.Empty, 0);
        
        var result = _validator.Validate(query);
        
        result.IsValid.Should().BeTrue();
    }
}
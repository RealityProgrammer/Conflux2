using Conflux.Application.Enums;
using Conflux.Application.Features.Conversation;

namespace Conflux.UnitTests.Features.Conversation.PinMessage;

[Category(nameof(PinMessage)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly PinMessageCommandValidator _validator = new();
    
    [Test]
    public void Validate_UndefinedAction_Fails() {
        var query = new PinMessageCommand(Guid.Empty, Guid.Empty, (MessagePinAction)int.MaxValue);
        
        var result = _validator.Validate(query);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(query.Action));
    }
}
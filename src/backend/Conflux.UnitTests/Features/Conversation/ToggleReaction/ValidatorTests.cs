using Conflux.Application.Enums;
using Conflux.Application.Features.Conversation;

namespace Conflux.UnitTests.Features.Conversation.ToggleReaction;

[Category(nameof(ToggleReaction)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly ToggleReactionCommandValidator _validator = new();

    [Test]
    public void Validate_UndefinedAction_Fails() {
        var command = new ToggleReactionCommand(Guid.Empty, Guid.Empty, string.Empty, (ReactionAction)int.MaxValue);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Action));
    }
    
    [Test]
    [Arguments("emoji.b1ab53cb-5441-4595-9a47-cb4722a5e87f", true), Arguments("unicode.\u1F44D", true), Arguments("random.aeiou", false)]
    public void Validate_ReactionKeysPrefix_MatchesExpectedValidity(string key, bool expectedValid) {
        var command = new ToggleReactionCommand(Guid.Empty, Guid.Empty, $"{key}", ReactionAction.Add);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.ReactionKey));
        }
    }

    [Test]
    [Arguments("random_string", false), Arguments("b1ab53cb-5441-4595-9a47-cb4722a5e87f", true)]
    public void Validate_ReactionKeysEmojiGuid_MatchesExpectedValidity(string value, bool expectedValid) {
        var command = new ToggleReactionCommand(Guid.Empty, Guid.Empty, $"emoji.{value}", ReactionAction.Add);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.ReactionKey));
        }
    }
}
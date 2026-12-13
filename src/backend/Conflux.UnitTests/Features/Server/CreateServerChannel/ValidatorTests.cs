using Conflux.Application.Features.Server;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Features.Server.CreateServerChannel;

[Category(nameof(CreateServerChannel)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly CreateServerChannelCommandValidator _validator = new();

    [Test]
    [Arguments(""), Arguments(null)]
    public void Validate_EmptyOrNullName_Fails(string? name) {
        var command = new CreateServerChannelCommand(Guid.Empty, name!, ChannelType.Text, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
    }
    
    [Test]
    [Arguments(1, true), Arguments(31, true), Arguments(32, true), Arguments(33, false)]
    public void Validate_NameLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new CreateServerChannelCommand(Guid.Empty, new('A', length), ChannelType.Text, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
        }
    }
    
    [Test]
    public void Validate_UndefinedType_Fails() {
        var command = new CreateServerChannelCommand(Guid.Empty, "test", (ChannelType)int.MaxValue, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Type));
    }
}
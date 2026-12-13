using Conflux.Application.Features.User;

namespace Conflux.UnitTests.Features.User.SetNames;

public sealed class ValidatorTests {
    private readonly SetNamesCommandValidator _validator = new();
    
    [Test]
    [Arguments(null), Arguments("")]
    public void Validate_EmptyOrNullUserName_Fails(string? value) {
        var command = new SetNamesCommand(value!, new('A', 8));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(SetNamesCommand.UserName));
    }
    
    [Test]
    [Arguments(7, false), Arguments(8, true), Arguments(9, true), Arguments(63, true), Arguments(64, true), Arguments(65, false)]
    public void Validate_UserNameLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new SetNamesCommand(new('A', length), new('A', 8));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(SetNamesCommand.UserName));
        }
    }
    
    [Test]
    [Arguments(null), Arguments("")]
    public void Validate_EmptyOrNullDisplayName_Fails(string? value) {
        var command = new SetNamesCommand(new('A', 8), value!);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(SetNamesCommand.DisplayName));
    }
    
    [Test]
    [Arguments(7, false), Arguments(8, true), Arguments(9, true), Arguments(47, true), Arguments(48, true), Arguments(49, false)]
    public void Validate_DisplayNameLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new SetNamesCommand(new('A', 8), new('A', length));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(SetNamesCommand.DisplayName));
        }
    }
}
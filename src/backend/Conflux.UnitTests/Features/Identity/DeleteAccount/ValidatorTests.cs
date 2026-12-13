using Conflux.Application.Features.Identity;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Features.Identity.DeleteAccount;

[Category(nameof(DeleteAccount)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly DeleteAccountCommandValidator _validator = new();

    [Test]
    public void Validate_UndefinedReasonValue_Fails() {
        var command = new DeleteAccountCommand((UserAccountDeleteReason)int.MaxValue, string.Empty, "Password1!");
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Reason));
    }

    [Test]
    [Arguments(""), Arguments("    "), Arguments(null)]
    public void Validate_EmptyOrNullOrWhitespaceExtraMessage_Succeeds(string? extraMessage) {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, string.Empty, "Password1!");
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(254, true), Arguments(255, true), Arguments(256, false)]
    public void Validate_ExtraMessageLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, new('A', length), "Password1!");
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.ExtraMessage));
        }
    }
    
    [Test]
    [Arguments(""), Arguments(null)]
    public void Validate_EmptyOrNullRestorationPassword_Fails(string? restorationPassword) {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, string.Empty, restorationPassword!);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.RestorationPassword));
    }

    [Test]
    public void Validate_WhitespaceRestorationPassword_Succeeds() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, string.Empty, "    ");

        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_RestorationPasswordAnyLength_Succeeds() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, "", new('A', 65536));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
}
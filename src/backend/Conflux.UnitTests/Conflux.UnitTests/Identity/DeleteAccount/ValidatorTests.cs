using Conflux.Application.Features.Identity;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Identity.DeleteAccount;

public sealed class ValidatorTests {
    private readonly DeleteAccountCommandValidator _validator = new();

    [Test]
    public void Validate_UndefinedReasonValue_Fails() {
        var command = new DeleteAccountCommand((UserAccountDeleteReason)int.MaxValue, string.Empty, "Password1!");
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(DeleteAccountCommand.Reason));
    }

    [Test]
    public void Validate_EmptyExtraMessage_Succeeds() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, string.Empty, "Password1!");
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ExtraMessageLength255_Succeeds() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, new('A', 255), "Password1!");
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ExtraMessageLength256_Fails() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, new('A', 256), "Password1!");
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(DeleteAccountCommand.ExtraMessage));
    }
    
    [Test]
    public void Validate_EmptyRestorationPassword_Fails() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, "", string.Empty);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(DeleteAccountCommand.RestorationPassword));
    }
    
    [Test]
    public void Validate_NullRestorationPassword_Fails() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, "", null!);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(DeleteAccountCommand.RestorationPassword));
    }
    
    [Test]
    public void Validate_RestorationPasswordAnyLength_Succeeds() {
        var command = new DeleteAccountCommand(UserAccountDeleteReason.Other, "", new('A', 65536));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
}
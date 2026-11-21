using Conflux.Application.Features.Server;
using Conflux.TestCommon.Attributes;

namespace Conflux.UnitTests.Server.WarnServerMember;

[Category("WarnServerMember"), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly WarnServerMemberCommandValidator _validator = new();

    [Test]
    public void Validate_EmptyReason_Succeeds() {
        var command = new WarnServerMemberCommand(Guid.Empty, Guid.Empty, string.Empty);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
    }
    
    [Test]
    public void Validate_NullReason_Succeeds() {
        var command = new WarnServerMemberCommand(Guid.Empty, Guid.Empty, null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ReasonLength255_Succeeds() {
        var command = new WarnServerMemberCommand(Guid.Empty, Guid.Empty, new('A', 255));
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ReasonLength256_Succeeds() {
        var command = new WarnServerMemberCommand(Guid.Empty, Guid.Empty, new('A', 256));
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ReasonLength257_Fails() {
        var command = new WarnServerMemberCommand(Guid.Empty, Guid.Empty, new('A', 257));
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(WarnServerMemberCommand.Reason));
    }
}
using Conflux.Application.Features.Server;

namespace Conflux.UnitTests.Server.BanServerMember;

public sealed class ValidatorTests {
    private readonly BanServerMemberCommandValidator _validator = new();

    [Test]
    public void Validate_EmptyReason_Succeeds() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, string.Empty, null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NullReason_Succeeds() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, null, null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ReasonLength255_Succeeds() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, new('A', 255), null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ReasonLength256_Succeeds() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, new('A', 256), null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ReasonLength257_Fails() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, new('A', 257), null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(BanServerMemberCommand.Reason));
    }
    
    [Test]
    public void Validate_NullDuration_Succeeds() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, "???", null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_PositiveDuration_Succeeds() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, "???", TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ZeroDuration_Fails() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, "???", TimeSpan.Zero);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(BanServerMemberCommand.Duration));
    }
    
    [Test]
    public void Validate_NegativeDuration_Fails() {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, "???", TimeSpan.FromMinutes(5).Negate());
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(BanServerMemberCommand.Duration));
    }
}
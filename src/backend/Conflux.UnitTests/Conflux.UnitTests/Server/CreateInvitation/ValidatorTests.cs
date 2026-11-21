using Conflux.Application.Features.Server;

namespace Conflux.UnitTests.Server.CreateInvitation;

public sealed class ValidatorTests {
    private readonly CreateServerInvitationCommandValidator _validator = new();

    [Test]
    public void Validate_NullMaxUses_Succeeds() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NegativeMaxUses_Fails() {
        var command = new CreateServerInvitationCommand(Guid.Empty, -1, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerInvitationCommand.MaxUses));
    }
    
    [Test]
    public void Validate_MaxUsesValue0_Fails() {
        var command = new CreateServerInvitationCommand(Guid.Empty, 0, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerInvitationCommand.MaxUses));
    }
    
    [Test]
    public void Validate_MaxUsesValue1_Succeeds() {
        var command = new CreateServerInvitationCommand(Guid.Empty, 1, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_MaxUsesValue500000_Succeeds() {
        var command = new CreateServerInvitationCommand(Guid.Empty, 500_000, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_MaxUses500001_Fails() {
        var command = new CreateServerInvitationCommand(Guid.Empty, 500_001, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command); 
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerInvitationCommand.MaxUses));
    }
    
    [Test]
    public void Validate_NegativeValidDuration_Fails() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, TimeSpan.FromMinutes(5).Negate());
        
        var result = _validator.Validate(command); 
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerInvitationCommand.ValidDuration));
    }
    
    [Test]
    public void Validate_ZeroValidDuration_Fails() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, TimeSpan.Zero);
        
        var result = _validator.Validate(command); 
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerInvitationCommand.ValidDuration));
    }
    
    [Test]
    public void Validate_PositiveValidDuration_Succeeds() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command); 
        
        result.IsValid.Should().BeTrue();
    }
}
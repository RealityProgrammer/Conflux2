using Conflux.Application.Features.Server;

namespace Conflux.UnitTests.Server.CreateServerRole;

public sealed class ValidatorTests {
    private readonly CreateServerRoleCommandValidator _validator = new();
    
    [Test]
    public void Validate_NullName_Fails() {
        var command = new CreateServerRoleCommand(Guid.Empty, null!);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerRoleCommand.Name));
    }
    
    [Test]
    public void Validate_EmptyName_Fails() {
        var command = new CreateServerRoleCommand(Guid.Empty, string.Empty);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerRoleCommand.Name));
    }
    
    [Test]
    public void Validate_NameLength32_Succeeds() {
        var command = new CreateServerRoleCommand(Guid.Empty, new('A', 32));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NameLength33_Fails() {
        var command = new CreateServerRoleCommand(Guid.Empty, new('A', 33));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerRoleCommand.Name));
    }
}
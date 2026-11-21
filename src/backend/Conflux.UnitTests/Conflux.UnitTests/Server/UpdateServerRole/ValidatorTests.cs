using Conflux.Application.Features.Server;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Server.UpdateServerRole;

public sealed class ValidatorTests {
    private readonly UpdateServerRoleCommandValidator _validator = new();

    [Test]
    public void Validator_NameNoValue_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, default, new(10), new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validator_NullName_Fails() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, null!, 100, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateServerRoleCommand.Name));
    }
    
    [Test]
    public void Validator_EmptyName_Fails() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, string.Empty, 100, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateServerRoleCommand.Name));
    }
    
    [Test]
    public void Validator_NameLength1_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "A", 100, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validator_NameLength32_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, new string('A', 32), 100, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validator_NameLength33_Fails() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, new string('A', 33), 100, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateServerRoleCommand.Name));
    }
    
    [Test]
    public void Validator_AuthorizeLevelNoValue_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "test", default, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validator_AuthorizeLevelNegative_Fails() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "test", -1, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateServerRoleCommand.AuthorizeLevel));
    }
    
    [Test]
    public void Validator_AuthorizeLevel0_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "test", 0, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validator_AuthorizeLevel500000_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "test", 500_000, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validator_AuthorizeLevel500001_Fails() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "test", 500_001, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateServerRoleCommand.AuthorizeLevel));
    }
}
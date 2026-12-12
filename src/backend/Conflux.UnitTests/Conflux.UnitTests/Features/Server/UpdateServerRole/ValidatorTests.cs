using Conflux.Application.Features.Server;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Features.Server.UpdateServerRole;

[Category(nameof(UpdateServerRole)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly UpdateServerRoleCommandValidator _validator = new();

    [Test]
    public void Validator_NameNoValue_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, default, new(10), new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(""), Arguments(null)]
    public void Validator_EmptyOrNullName_Fails(string? name) {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, name!, 100, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
    }
    
    [Test]
    [Arguments(1, true), Arguments(31, true), Arguments(32, true), Arguments(33, false)]
    public void Validator_NameLength_MatchesExpectedValidity(int length, bool expectedValidity) {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, new string('A', length), 100, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValidity);

        if (!expectedValidity) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
        }
    }
    
    [Test]
    public void Validator_AuthorizeLevelNoValue_Succeeds() {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "test", default, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(-1, false), Arguments(0, true), Arguments(1, true), Arguments(CommunityServerRole.MaxAuthorizeLevel - 1, true), Arguments(CommunityServerRole.MaxAuthorizeLevel, true), Arguments(CommunityServerRole.MaxAuthorizeLevel + 1, false)]
    public void Validator_AuthorizeLevel_MatchesExpectedValidity(int value, bool expectedValid) {
        var command = new UpdateServerRoleCommand(Guid.Empty, Guid.Empty, "test", value, new Dictionary<ServerPermission, PermissionState>());
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.AuthorizeLevel));
        }
    }
}
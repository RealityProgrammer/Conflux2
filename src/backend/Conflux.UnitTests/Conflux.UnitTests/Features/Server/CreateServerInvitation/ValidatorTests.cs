using Conflux.Application.Features.Server;

namespace Conflux.UnitTests.Features.Server.CreateServerInvitation;

[Category(nameof(CreateServerInvitation)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly CreateServerInvitationCommandValidator _validator = new();

    [Test]
    public void Validate_NullMaxUses_Succeeds() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }

    [Test]
    [Arguments(-1, false), Arguments(0, false), Arguments(1, true), Arguments(499_999, true), Arguments(500_000, true), Arguments(500_001, false)]
    public void Validate_MaxUses_MatchesExpectedValidity(int value, bool expectedValid) {
        var command = new CreateServerInvitationCommand(Guid.Empty, value, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.MaxUses));
        }
    }
    
    [Test]
    [Arguments(0), Arguments(-1)]
    public void Validate_ZeroOrNegativeValidDuration_Fails(int duration) {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, TimeSpan.FromSeconds(duration));
        
        var result = _validator.Validate(command); 
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.ValidDuration));
    }
    
    [Test]
    public void Validate_PositiveValidDuration_Succeeds() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, TimeSpan.FromMinutes(5));
        
        var result = _validator.Validate(command); 
        
        result.IsValid.Should().BeTrue();
    }
}
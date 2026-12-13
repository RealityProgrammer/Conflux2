using Conflux.Application.Enums;
using Conflux.Application.Features.Server;
using Conflux.Domain.Entities;

namespace Conflux.UnitTests.Features.Server.CreateServerInvitation;

[Category(nameof(CreateServerInvitation)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly CreateServerInvitationCommandValidator _validator = new();

    [Test]
    public void Validate_NullMaxUses_Succeeds() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, InvitationExpireAfter.FiveMinutes);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }

    [Test]
    [Arguments(-1, false), Arguments(0, false), Arguments(1, true), Arguments(499_999, true), Arguments(500_000, true), Arguments(500_001, false)]
    public void Validate_MaxUses_MatchesExpectedValidity(int value, bool expectedValid) {
        var command = new CreateServerInvitationCommand(Guid.Empty, value, InvitationExpireAfter.FiveMinutes);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.MaxUses));
        }
    }
    
    [Test]
    public void Validate_UndefinedExpireAfter_Fails() {
        var command = new CreateServerInvitationCommand(Guid.Empty, null, (InvitationExpireAfter)int.MaxValue);
        
        var result = _validator.Validate(command); 
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.ExpireAfter));
    }
}
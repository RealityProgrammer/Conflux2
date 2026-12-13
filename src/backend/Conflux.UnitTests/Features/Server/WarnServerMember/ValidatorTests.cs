using Conflux.Application.Features.Server;

namespace Conflux.UnitTests.Features.Server.WarnServerMember;

[Category(nameof(WarnServerMember)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly WarnServerMemberCommandValidator _validator = new();

    [Test]
    [Arguments(""), Arguments(null)]
    public void Validate_EmptyOrNullReason_Succeeds(string? reason) {
        var command = new WarnServerMemberCommand(Guid.Empty, Guid.Empty, reason);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(1, true), Arguments(255, true), Arguments(256, true), Arguments(257, false)]
    public void Validate_ReasonLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new WarnServerMemberCommand(Guid.Empty, Guid.Empty, new('A', length));
        
        var result = _validator.Validate(command);

        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Reason));
        }
    }
}
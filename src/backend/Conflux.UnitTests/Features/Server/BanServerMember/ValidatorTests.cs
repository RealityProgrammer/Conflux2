using Conflux.Application.Features.Server;

namespace Conflux.UnitTests.Features.Server.BanServerMember;

[Category(nameof(BanServerMember)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly BanServerMemberCommandValidator _validator = new();

    [Test]
    [Arguments(""), Arguments(null), Arguments("     ")]
    public void Validate_EmptyOrNullOrWhitespaceReason_Succeeds(string? reason) {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, reason, null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(255, true), Arguments(256, true), Arguments(257, false)]
    public void Validate_ReasonLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, new('A', length), null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Reason));
        }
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
    [Arguments(0), Arguments(-1)]
    public void Validate_ZeroOrNegativeDuration_Fails(int duration) {
        var command = new BanServerMemberCommand(Guid.Empty, Guid.Empty, "???", TimeSpan.FromSeconds(duration));
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Duration));
    }
}
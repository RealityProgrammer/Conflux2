using Conflux.Application.Features.Server;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Server.CreateServerChannelCategory;

[Category(nameof(CreateServerChannelCategory)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private readonly CreateServerChannelCategoryCommandValidator _validator = new();

    [Test]
    [Arguments(""), Arguments(null)]
    public void Validate_EmptyOrNullName_Fails(string? name) {
        var command = new CreateServerChannelCategoryCommand(Guid.Empty, name!);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
    }
    
    [Test]
    [Arguments(1, true), Arguments(31, true), Arguments(32, true), Arguments(33, false)]
    public void Validate_NameLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new CreateServerChannelCategoryCommand(Guid.Empty, new('A', length));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
        }
    }
}
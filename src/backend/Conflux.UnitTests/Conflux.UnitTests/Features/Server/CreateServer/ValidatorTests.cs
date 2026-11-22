using Conflux.Application.Features.Server;
using Conflux.Application.Options;
using Humanizer;
using Microsoft.Extensions.Options;

namespace Conflux.UnitTests.Features.Server.CreateServer;

[Category(nameof(CreateServer)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private static readonly int MaxAvatarSize = (int)256.Kilobytes().Bytes;
    
    private readonly CreateServerCommandValidator _validator = new(Options.Create(new MediaOptions {
        MaxAvatarSize = MaxAvatarSize,
    }));
    
    [Test]
    [Arguments(""), Arguments(null)]
    public void Validate_EmptyOrNullName_Fails(string? name) {
        var command = new CreateServerCommand(name!, Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
    }
    
    [Test]
    [Arguments(1, true), Arguments(47, true), Arguments(48, true), Arguments(49, false)]
    public void Validate_NameLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new CreateServerCommand(new('A', length), Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Name));
        }
    }
    
    [Test]
    public void Validate_NullAvatar_Succeeds() {
        var command = new CreateServerCommand("test", null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_AvatarContentSizeSmallerThanMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxAvatarSize - 1);
        
        var command = new CreateServerCommand("test", stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_AvatarContentSizeEqualsToMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxAvatarSize);
        
        var command = new CreateServerCommand("test", stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_AvatarContentSizeLargerThanMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxAvatarSize + 1);
        
        var command = new CreateServerCommand("test", stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.AvatarStream));
    }
}
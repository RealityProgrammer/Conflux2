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

    public static IEnumerable<Func<(int Size, bool ExpectedValid)>> AvatarContentSizeValidateDataSource() {
        yield return () => (MaxAvatarSize - 1, true);
        yield return () => (MaxAvatarSize, true);
        yield return () => (MaxAvatarSize + 1, false);
    }
    
    [Test]
    [MethodDataSource(typeof(ValidatorTests), nameof(AvatarContentSizeValidateDataSource))]
    public void Validate_AvatarStreamLength_MatchesExpectedValidity(int contentSize, bool expectedValid) {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(contentSize);
        
        var command = new CreateServerCommand("test", stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Avatar));
        }
    }
}
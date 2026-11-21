using Conflux.Application.Features.Server;
using Conflux.Application.Options;
using Humanizer;
using Microsoft.Extensions.Options;

namespace Conflux.UnitTests.Server.CreateEmoji;

public sealed class ValidatorTests {
    // max emoji size 256KB for testing purpose
    private static readonly int MaxEmojiSize = (int)256.Kilobytes().Bytes;
    
    private readonly CreateEmojiCommandValidator _validator = new(Options.Create(new MediaOptions {
        MaxEmojiSize = MaxEmojiSize,
    }));
    
    [Test]
    public void Validate_NullShortCode_Fails() {
        var command = new CreateEmojiCommand(Guid.Empty, null!, Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateEmojiCommand.ShortCode));
    }
    
    [Test]
    public void Validate_EmptyShortCode_Fails() {
        var command = new CreateEmojiCommand(Guid.Empty, string.Empty, Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateEmojiCommand.ShortCode));
    }

    [Test]
    public void Validate_ShortCodeLength48_Succeeds() {
        var command = new CreateEmojiCommand(Guid.Empty, new('A', 48), Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ShortCodeLength49_Fails() {
        var command = new CreateEmojiCommand(Guid.Empty, new('A', 49), Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateEmojiCommand.ShortCode));
    }
    
    [Test]
    public void Validate_ShortCodeInvalidCharacter_Fails() {
        var command = new CreateEmojiCommand(Guid.Empty, "pepe!", Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateEmojiCommand.ShortCode));
    }
    
    [Test]
    public void Validate_ShortCodeAllowDashAndUnderscore_Succeeds() {
        var command = new CreateEmojiCommand(Guid.Empty, "pepe-rain_2", Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NullImage_Fails() {
        var command = new CreateEmojiCommand(Guid.Empty, "test", null!);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateEmojiCommand.Image));
    }

    [Test]
    public void Validate_ImageContentSizeSmallerThanMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxEmojiSize - 1);
        
        var command = new CreateEmojiCommand(Guid.Empty, "test", stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ImageContentSizeEqualsToMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxEmojiSize);
        
        var command = new CreateEmojiCommand(Guid.Empty, "test", stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_ImageContentSizeLargerThanMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxEmojiSize + 1);
        
        var command = new CreateEmojiCommand(Guid.Empty, "test", stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateEmojiCommand.Image));
    }
}
using Conflux.Application.Features.Server;
using Conflux.Application.Options;
using Humanizer;
using Microsoft.Extensions.Options;

namespace Conflux.UnitTests.Server.CreateServer;

public sealed class ValidatorTests {
    private static readonly int MaxAvatarSize = (int)256.Kilobytes().Bytes;
    
    private readonly CreateServerCommandValidator _validator = new(Options.Create(new MediaOptions {
        MaxAvatarSize = MaxAvatarSize,
    }));
    
    [Test]
    public void Validate_NullName_Fails() {
        var command = new CreateServerCommand(null!, Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerCommand.Name));
    }
    
    [Test]
    public void Validate_EmptyName_Fails() {
        var command = new CreateServerCommand(string.Empty, Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerCommand.Name));
    }
    
    [Test]
    public void Validate_NameLength48_Succeeds() {
        var command = new CreateServerCommand(new('A', 48), Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NameLength49_Succeeds() {
        var command = new CreateServerCommand(new('A', 49), Stream.Null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerCommand.Name));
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
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerCommand.AvatarStream));
    }
}
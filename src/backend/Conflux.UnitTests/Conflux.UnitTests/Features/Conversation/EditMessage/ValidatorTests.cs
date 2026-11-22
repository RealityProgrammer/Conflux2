using Conflux.Application.Features.Conversation;
using Conflux.Application.Options;
using Humanizer;
using Microsoft.Extensions.Options;

namespace Conflux.UnitTests.Features.Conversation.EditMessage;

[Category(nameof(EditMessage)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private static readonly int MaxMessageAttachmentSize = (int)10.Megabytes().Bytes;
    
    private readonly EditMessageCommandValidator _validator = new(Options.Create(new MediaOptions {
        MaxMessageAttachmentSize = MaxMessageAttachmentSize,
    }));

    [Test]
    public void Validate_BodyNoValue_Succeeds() {
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], []);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_BodyLength4000_Succeeds() {
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, new string('A', 4000), [], []);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_BodyLength4001_Fails() {
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, new string('A', 4001), [], []);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Body));
    }
    
    [Test]
    public void Validate_EmptyRemoveAttachmentIds_Succeeds() {
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], []);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_EmptyAddAttachments_Succeeds() {
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], []);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_AddAttachmentsLength4_Succeeds() {
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], [
            new("file1", Substitute.For<Stream>()),
            new("file2", Substitute.For<Stream>()),
            new("file3", Substitute.For<Stream>()),
            new("file4", Substitute.For<Stream>()),
        ]);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_AddAttachmentsLength5_Succeeds() {
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], [
            new("file1", Substitute.For<Stream>()),
            new("file2", Substitute.For<Stream>()),
            new("file3", Substitute.For<Stream>()),
            new("file4", Substitute.For<Stream>()),
            new("file5", Substitute.For<Stream>()),
        ]);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.AddAttachments));
    }
    
    [Test]
    public void Validate_AddAttachmentsContentSizeSmallerThanMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxMessageAttachmentSize - 1);
        
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], [
            new("file", stream),
        ]);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_AddAttachmentsContentSizeEqualToMaximum_Succeeds() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxMessageAttachmentSize);
        
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], [
            new("file", stream),
        ]);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_AddAttachmentsContentSizeLargerThanMaximum_Fails() {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(MaxMessageAttachmentSize + 1);
        
        var command = new EditMessageCommand(Guid.Empty, Guid.Empty, default, [], [
            new("file", stream),
        ]);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == $"{nameof(command.AddAttachments)}[0]");
    }
}
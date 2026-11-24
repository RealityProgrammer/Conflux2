using Conflux.Application.Dto;
using Conflux.Application.Features.Conversation;
using Conflux.Application.Options;
using Humanizer;
using Microsoft.Extensions.Options;

namespace Conflux.UnitTests.Features.Conversation.SendMessage;

[Category(nameof(EditMessage)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private static readonly int MaxMessageAttachmentSize = (int)10.Megabytes().Bytes;
    
    private readonly SendMessageCommandValidator _validator = new(Options.Create(new MediaOptions {
        MaxMessageAttachmentSize = MaxMessageAttachmentSize,
    }));
    
    [Test]
    [Arguments(1, true), Arguments(3999, true), Arguments(4000, true), Arguments(4001, false)]
    public void Validate_BodyLength_MatchesExpectedValidity(int length, bool expectedValidity) {
        var command = new SendMessageCommand(Guid.Empty, new('A', length), [], null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValidity);

        if (!expectedValidity) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Body));
        }
    }

    [Test]
    [Arguments(1, true), Arguments(3, true), Arguments(4, true), Arguments(5, false)]
    public void Validate_AttachmentsLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new SendMessageCommand(
            Guid.Empty, 
            null, 
            [..Enumerable.Range(1, length).Select(i => new UploadFile($"file{i}", Substitute.For<Stream>()))], 
            null
        );
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Attachments));
        }
    }
    
    public static IEnumerable<Func<(int Size, bool ExpectedValid)>> AttachmentsContentSizeValidateDataSource() {
        yield return () => (MaxMessageAttachmentSize - 1, true);
        yield return () => (MaxMessageAttachmentSize, true);
        yield return () => (MaxMessageAttachmentSize + 1, false);
    }
    
    [Test]
    [MethodDataSource(typeof(ValidatorTests), nameof(AttachmentsContentSizeValidateDataSource))]
    public void Validate_AddAttachmentsContentSize_MatchesExpectedValidity(int length, bool expectedValid) {
        var stream = Substitute.For<Stream>();
        stream.Length.Returns(length);
        
        var command = new SendMessageCommand(Guid.Empty, string.Empty, [
            new("file", stream),
        ], null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == $"{nameof(command.Attachments)}[0]");
        }
    }

    [Test]
    public void Validate_BodyOnly_Succeeds() {
        var command = new SendMessageCommand(Guid.Empty, "Hello world!", [], null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(""), Arguments(null)]
    public void Validate_AttachmentsOnlyWithNullOrEmptyBody_Succeeds(string? body) {
        var command = new SendMessageCommand(Guid.Empty, body, [
            new("file", Stream.Null),
        ], null);
        
        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public async Task Validate_BothBodyAndAttachment_Succeeds() {
        var command = new SendMessageCommand(Guid.Empty, "Hello world!", [
            new("file", Stream.Null),
        ], null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeTrue();
    }

    [Test]
    [Arguments(""), Arguments(null)]
    public async Task Validate_EmptyOrNullBodyWithNoAttachments_Fails(string? body) {
        var command = new SendMessageCommand(Guid.Empty, body, [], null);
        
        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(command.Body) || e.PropertyName == nameof(command.Attachments));
    }
}
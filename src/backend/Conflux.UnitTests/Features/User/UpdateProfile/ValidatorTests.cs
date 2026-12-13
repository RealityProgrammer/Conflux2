using Conflux.Application.Features.User;
using Conflux.Application.Options;
using Conflux.Domain.Enums;
using Humanizer;
using Microsoft.Extensions.Options;

namespace Conflux.UnitTests.Features.User.UpdateProfile;

[Category(nameof(UpdateProfile)), CategoryPrefixDisplayName]
public sealed class ValidatorTests {
    private static readonly int MaxAvatarSize = (int)10.Megabytes().Bytes;
    private static readonly int MaxBannerSize = (int)10.Megabytes().Bytes;
    
    private readonly UpdateProfileCommandValidator _validator = new(Options.Create(new MediaOptions {
        MaxAvatarSize = MaxAvatarSize,
        MaxBannerSize = MaxBannerSize,
    }));
    
    [Test]
    public void Validate_NoValues_Succeeds() {
        var command = new UpdateProfileCommand(default, default, default, default, default, default);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }

    [Test]
    [Arguments(null), Arguments("")]
    public void Validate_EmptyOrNullDisplayName_Fails(string? value) {
        var command = new UpdateProfileCommand(value!, default, default, default, default, default);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateProfileCommand.DisplayName));
    }

    [Test]
    [Arguments(7, false), Arguments(8, true), Arguments(9, true), Arguments(47, true), Arguments(48, true), Arguments(49, false)]
    public void Validate_DisplayNameLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new UpdateProfileCommand(new string('A', length), default, default, default, default, default);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);

        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateProfileCommand.DisplayName));
        }
    }
    
    [Test]
    [Arguments(null), Arguments("")]
    public void Validate_EmptyOrNullPronouns_Succeeds(string? value) {
        var command = new UpdateProfileCommand(default, value, default, default, default, default);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(1, true), Arguments(31, true), Arguments(32, true), Arguments(33, false)]
    public void Validate_PronounsLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new UpdateProfileCommand(default,  new string('A', length), default, default, default, default);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);
        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateProfileCommand.Pronouns));
        }
    }
    
    [Test]
    [Arguments(null), Arguments("")]
    public void Validate_EmptyOrNullBiography_Succeeds(string? value) {
        var command = new UpdateProfileCommand(default, value, default, default, default, default);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    [Arguments(1, true), Arguments(254, true), Arguments(255, true), Arguments(256, false)]
    public void Validate_BiographyLength_MatchesExpectedValidity(int length, bool expectedValid) {
        var command = new UpdateProfileCommand(default, default, new string('A', length), default, default, default);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);
        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateProfileCommand.Biography));
        }
    }
    
    [Test]
    public void Validate_UndefinedManualPresenceStatus_Fails() {
        var command = new UpdateProfileCommand(default, default, default, (PresenceStatus)int.MaxValue, default, default);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateProfileCommand.ManualPresenceStatus));
    }
    
    public static IEnumerable<Func<(int Size, bool ExpectedValid)>> AvatarContentSizeValidateDataSource() {
        yield return () => (MaxAvatarSize - 1, true);
        yield return () => (MaxAvatarSize, true);
        yield return () => (MaxAvatarSize + 1, false);
    }
    
    [Test]
    [MethodDataSource(typeof(ValidatorTests), nameof(AvatarContentSizeValidateDataSource))]
    public void Validate_AvatarStreamLength_MatchesExpectedValidity(int contentSize, bool expectedValid) {
        Stream stream = Substitute.For<Stream>();
        stream.Length.Returns(contentSize);
        
        var command = new UpdateProfileCommand(default, default, default, default, stream, default);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);
        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateProfileCommand.Avatar));
        }
    }
    
    public static IEnumerable<Func<(int Size, bool ExpectedValid)>> BannerContentSizeValidateDataSource() {
        yield return () => (MaxAvatarSize - 1, true);
        yield return () => (MaxAvatarSize, true);
        yield return () => (MaxAvatarSize + 1, false);
    }
    
    [Test]
    [MethodDataSource(typeof(ValidatorTests), nameof(AvatarContentSizeValidateDataSource))]
    public void Validate_BannerStreamLength_MatchesExpectedValidity(int contentSize, bool expectedValid) {
        Stream stream = Substitute.For<Stream>();
        stream.Length.Returns(contentSize);
        
        var command = new UpdateProfileCommand(default, default, default, default, default, stream);

        var result = _validator.Validate(command);
        
        result.IsValid.Should().Be(expectedValid);
        if (!expectedValid) {
            result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateProfileCommand.Banner));
        }
    }
}
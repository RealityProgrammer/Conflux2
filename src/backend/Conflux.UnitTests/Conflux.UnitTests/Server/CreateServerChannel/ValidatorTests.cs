using Conflux.Application.Features.Server;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Server.CreateServerChannel;

public sealed class ValidatorTests {
    private readonly CreateServerChannelCommandValidator _validator = new();

    [Test]
    public void Validate_NullName_Fails() {
        var command = new CreateServerChannelCommand(Guid.Empty, null!, ChannelType.Text, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerChannelCommand.Name));
    }
    
    [Test]
    public void Validate_EmptyName_Fails() {
        var command = new CreateServerChannelCommand(Guid.Empty, string.Empty, ChannelType.Text, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerChannelCommand.Name));
    }
    
    [Test]
    public void Validate_NameLength32_Succeeds() {
        var command = new CreateServerChannelCommand(Guid.Empty, new('A', 32), ChannelType.Text, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NameLength33_Fails() {
        var command = new CreateServerChannelCommand(Guid.Empty, new('A', 33), ChannelType.Text, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerChannelCommand.Name));
    }
    
    [Test]
    public void Validate_UndefinedType_Fails() {
        var command = new CreateServerChannelCommand(Guid.Empty, "test", (ChannelType)int.MaxValue, null);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerChannelCommand.Type));
    }
}
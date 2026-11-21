using Conflux.Application.Features.Server;
using Conflux.Domain.Enums;

namespace Conflux.UnitTests.Server.CreateServerChannelCategory;

public sealed class ValidatorTests {
    private readonly CreateServerChannelCategoryCommandValidator _validator = new();

    [Test]
    public void Validate_NullName_Fails() {
        var command = new CreateServerChannelCategoryCommand(Guid.Empty, null!);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerChannelCategoryCommand.Name));
    }
    
    [Test]
    public void Validate_EmptyName_Fails() {
        var command = new CreateServerChannelCategoryCommand(Guid.Empty, string.Empty);
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerChannelCategoryCommand.Name));
    }
    
    [Test]
    public void Validate_NameLength32_Succeeds() {
        var command = new CreateServerChannelCategoryCommand(Guid.Empty, new('A', 32));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeTrue();
    }
    
    [Test]
    public void Validate_NameLength33_Fails() {
        var command = new CreateServerChannelCategoryCommand(Guid.Empty, new('A', 33));
        
        var result = _validator.Validate(command);
        
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateServerChannelCategoryCommand.Name));
    }
}
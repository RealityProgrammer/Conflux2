using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Conflux.IntegrationTests.Services;

public sealed class BlobStorageTests : IntegrationTestsBase {
    [Test]
    public async Task Upload_Successfully_UploadsExpectedObject() {
        await using var scope = Factory.Services.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<IBlobStorage>();
        
        using MemoryStream ms = new MemoryStream();
        ms.Write("Hello world"u8);

        await service.Upload("file", ms, "application/text");

        (await service.Exists("file")).Should().BeTrue();
        await using var stream = await service.GetStream("file");
        stream.Should().NotBeNull();
        
        using var reader = new StreamReader(stream);
        (await reader.ReadToEndAsync()).Should().Be("Hello world");
    }
    
    [Test]
    public async Task Delete_Successfully_DeletesExpectedObject() {
        await using var scope = Factory.Services.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<IBlobStorage>();
        
        using MemoryStream ms = new MemoryStream();
        ms.Write("Hello world"u8);

        await service.Upload("file", ms, "application/text");

        var result = await service.Delete("file");
        
        result.IsSuccess.Should().BeTrue();
        (await service.Exists("file")).Should().BeFalse();
    }
    
    [Test]
    public async Task Delete_FileNotExists_ReturnsExpectedResult() {
        await using var scope = Factory.Services.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<IBlobStorage>();

        var act = async () => await service.Delete("file");

        var result = (await act.Should().NotThrowAsync()).Which;
        
        result.IsSuccess.Should().BeTrue();
    }
    
    [Test]
    public async Task Copy_Successfully_DuplicatesExpectedObject() {
        await using var scope = Factory.Services.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<IBlobStorage>();
        
        using MemoryStream ms = new MemoryStream();
        ms.Write("Hello world"u8);

        await service.Upload("file1", ms, "application/text");

        var result = await service.Copy("file1", "file2");
        
        result.IsSuccess.Should().BeTrue();
        (await service.Exists("file1")).Should().BeTrue();
        (await service.Exists("file2")).Should().BeTrue();
    }
    
    [Test]
    public async Task Copy_FileNotExists_ReturnsExpectedResult() {
        await using var scope = Factory.Services.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<IBlobStorage>();
        
        var result = await service.Copy("file1", "file2");
        
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(nameof(Errors.FileNotExists));
    }
}
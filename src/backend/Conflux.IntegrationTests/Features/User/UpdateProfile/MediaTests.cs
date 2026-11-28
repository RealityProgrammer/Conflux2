using Conflux.TestCommon.Attributes;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace Conflux.IntegrationTests.Features.User.UpdateProfile;

[Category(nameof(UpdateProfile)), CategoryPrefixDisplayName]
public sealed class MediaTests : TestsBase {
    [Test]
    public async Task UpdateProfile_AddAvatarSuccessful_UploadFileAndUpdateAvatarVersion() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();

        using MultipartFormDataContent formContent = new();
        AddMediaUpdateContent(formContent, stream, default);
        
        using var response = await client.PatchAsync("api/users/me/profile", formContent);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.AvatarVersion.Should().Be(1);
    }
    
    [Test]
    public async Task UpdateProfile_OverwriteAvatarSuccessful_UploadFileAndIncrementAvatarVersion() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        await using var stream1 = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream1.Should().NotBeNull();

        using MultipartFormDataContent formContent1 = new();
        AddMediaUpdateContent(formContent1, stream1, default);
        
        var response1 = await client.PatchAsync("api/users/me/profile", formContent1);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        await using var stream2 = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.256x256.png");
        stream2.Should().NotBeNull();
        
        using MultipartFormDataContent formContent2 = new();
        AddMediaUpdateContent(formContent2, stream2, default);
        
        var response2 = await client.PatchAsync("api/users/me/profile", formContent2);
        response2.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.AvatarVersion.Should().Be(2);
    }
    
    [Test]
    public async Task UpdateProfile_DeleteAvatarSuccessful_DeleteFileAndSetAvatarVersionToNull() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();

        using MultipartFormDataContent formContent1 = new();
        AddMediaUpdateContent(formContent1, stream, default);
        
        var response1 = await client.PatchAsync("api/users/me/profile", formContent1);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        using MultipartFormDataContent formContent2 = new();
        AddMediaUpdateContent(formContent2, new(null), default);
        
        var response2 = await client.PatchAsync("api/users/me/profile", formContent2);
        response2.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.AvatarVersion.Should().Be(null);
    }
    
    [Test]
    public async Task UpdateProfile_AddBannerSuccessful_UploadFileAndUpdateBannerVersion() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.160x90.png");
        stream.Should().NotBeNull();
        
        using MultipartFormDataContent formContent = new();
        AddMediaUpdateContent(formContent, default, stream);

        using var response = await client.PatchAsync("api/users/me/profile", formContent);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.BannerVersion.Should().Be(1);
    }
    
    [Test]
    public async Task UpdateProfile_OverwriteBannerSuccessful_UploadFileAndIncrementBannerVersion() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        await using var stream1 = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream1.Should().NotBeNull();

        using MultipartFormDataContent formContent1 = new();
        AddMediaUpdateContent(formContent1, default, stream1);
        
        var response1 = await client.PatchAsync("api/users/me/profile", formContent1);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        await using var stream2 = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.256x256.png");
        stream2.Should().NotBeNull();
        
        using MultipartFormDataContent formContent2 = new();
        AddMediaUpdateContent(formContent2, default, stream2);
        
        var response2 = await client.PatchAsync("api/users/me/profile", formContent2);
        response2.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.BannerVersion.Should().Be(2);
    }
    
    [Test]
    public async Task UpdateProfile_DeleteBannerSuccessful_DeleteFileAndSetBannerVersionToNull() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();

        using MultipartFormDataContent formContent1 = new();
        AddMediaUpdateContent(formContent1, default, stream);
        
        var response1 = await client.PatchAsync("api/users/me/profile", formContent1);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        using MultipartFormDataContent formContent2 = new();
        AddMediaUpdateContent(formContent2, default, new(null));
        
        var response2 = await client.PatchAsync("api/users/me/profile", formContent2);
        response2.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.BannerVersion.Should().Be(null);
    }
}

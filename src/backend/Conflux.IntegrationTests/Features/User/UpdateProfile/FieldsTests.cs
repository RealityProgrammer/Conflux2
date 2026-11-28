using Conflux.Domain.Enums;
using Conflux.TestCommon.Attributes;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.User.UpdateProfile;

[Category(nameof(UpdateProfile)), CategoryPrefixDisplayName]
public sealed class FieldsTests : TestsBase {
    [Test]
    public async Task UpdateProfile_UpdateBasicFieldsSuccessfully_UpdateDatabaseValues() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        using MultipartFormDataContent formContent = new MultipartFormDataContent();
        formContent.Add(new StringContent("TestUser"), "displayName");
        formContent.Add(new StringContent("Test-Pronouns"), "pronouns");
        formContent.Add(new StringContent("Test-Biography"), "biography");
        formContent.Add(new StringContent(nameof(PresenceStatus.Offline)), "manualPresenceStatus");
        AddMediaUpdateContent(formContent, default, default);
        
        using var response = await client.PatchAsync("api/users/me/profile", formContent);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.DisplayName.Should().Be("TestUser");
        userEntity.Pronouns.Should().Be("Test-Pronouns");
        userEntity.Biography.Should().Be("Test-Biography");
        userEntity.ManualPresenceStatus.Should().Be(PresenceStatus.Offline);
        userEntity.AvatarVersion.Should().BeNull();
        userEntity.BannerVersion.Should().BeNull();
    }
}

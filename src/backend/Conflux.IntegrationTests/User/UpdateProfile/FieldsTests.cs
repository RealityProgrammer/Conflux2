using Conflux.Domain.Enums;
using Conflux.TestCommon.Attributes;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace Conflux.IntegrationTests.User.UpdateProfile;

[Category(nameof(UpdateProfile)), CategoryPrefixDisplayName]
public sealed class FieldsTests : TestsBase {
    [Test]
    public async Task UpdateProfile_UpdateBasicFieldsSuccessfully_UpdateDatabaseValues() {
        var client = Factory.CreateClient();

        var email = $"{GetIsolatedName("user")}@example.com";
        await CreateAndAuthenticateUser(client, email, "Password1!");
        
        using MultipartFormDataContent formContent = new MultipartFormDataContent();
        formContent.Add(new StringContent("TestUser"), "displayName");
        formContent.Add(new StringContent("Test-Pronouns"), "pronouns");
        formContent.Add(new StringContent("Test-Biography"), "biography");
        formContent.Add(new StringContent(nameof(PresenceStatus.Offline)), "manualPresenceStatus");
        AddMediaUpdateContent(formContent, default, default);
        
        var response = await client.PatchAsync("api/users/me/profile", formContent);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateVerificationDbContext();

        var user = await dbContext.Users.Where(u => u.Email == email).FirstOrDefaultAsync();
        user.Should().NotBeNull();
        user.DisplayName.Should().Be("TestUser");
        user.Pronouns.Should().Be("Test-Pronouns");
        user.Biography.Should().Be("Test-Biography");
        user.ManualPresenceStatus.Should().Be(PresenceStatus.Offline);
        user.AvatarVersion.Should().BeNull();
        user.BannerVersion.Should().BeNull();
    }
}

using Conflux.TestCommon.Attributes;

namespace Conflux.IntegrationTests.Features.User.UpdateProfile;

[Category(nameof(UpdateProfile)), CategoryPrefixDisplayName]
public sealed class AccessTests : TestsBase {
    [Test]
    public async Task UpdateProfile_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using MultipartFormDataContent formContent = new MultipartFormDataContent();

        using var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task UpdateProfile_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using MultipartFormDataContent formContent = new MultipartFormDataContent();

        using var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task UpdateProfile_NoInitialProfile_AllowThrough() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        await LoginUser(client, 1);

        using MultipartFormDataContent formContent = new MultipartFormDataContent();

        using var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }
}
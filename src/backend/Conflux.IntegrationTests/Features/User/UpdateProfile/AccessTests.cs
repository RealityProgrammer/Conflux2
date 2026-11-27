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
}
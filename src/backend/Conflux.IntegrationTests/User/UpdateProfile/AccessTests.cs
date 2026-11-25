using Conflux.TestCommon.Attributes;
using System.Net;

namespace Conflux.IntegrationTests.User.UpdateProfile;

[Category(nameof(UpdateProfile)), CategoryPrefixDisplayName]
public sealed class AccessTests : TestsBase {
    [Test]
    public async Task UpdateProfile_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using MultipartFormDataContent formContent = new MultipartFormDataContent();

        var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
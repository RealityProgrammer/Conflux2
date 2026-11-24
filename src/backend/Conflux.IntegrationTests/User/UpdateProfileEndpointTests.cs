using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Dto;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Conflux.IntegrationTests.User;

public class UpdateProfileEndpointTests : IntegrationTestsBase {
    [Test]
    public async Task UpdateProfile_Unauthorized_Return401() {
        var client = Factory.CreateClient();

        MultipartFormDataContent formContent = new MultipartFormDataContent();
        formContent.Add(new StringContent("TestUser"), "displayName");

        var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task UpdateProfile_ShortDisplayName_Return400() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, $"{GetIsolatedName("user")}@example.com", "Password1!");
        
        MultipartFormDataContent formContent = new MultipartFormDataContent();
        formContent.Add(new StringContent(new('A', 3)), "displayName");
        formContent.Add(new StringContent(nameof(FileOperationType.NoMod)), "avatar.type");
        formContent.Add(new StringContent(nameof(FileOperationType.NoMod)), "banner.type");
        
        var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        apiResponse.Error.Details.Should().BeOfType<JsonElement>()
            .Which.Deserialize<Dictionary<string, string[]>>().Should().ContainKey("displayName");
    }

    [Test]
    public async Task UpdateProfile_DisplayName() {
        
    }
}

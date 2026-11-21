using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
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
        formContent.Add(new StringContent(string.Join('\0', Enumerable.Repeat('A', 3))), "displayName");
        
        var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>();
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));

        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which.Key.Should().Be("displayName");
    }
}

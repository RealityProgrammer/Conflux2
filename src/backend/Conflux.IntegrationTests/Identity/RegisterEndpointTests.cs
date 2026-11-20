using Conflux.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;

namespace Conflux.IntegrationTests.Identity;

public class RegisterEndpointTests : IntegrationTestsBase {
    [Test]
    public async Task Register_WithMissingEmail_Return400() {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("api/auth/register", new {
            password = "Password1!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task Register_WithMissingPassword_Return400() {
        var client = Factory.CreateClient();
        
        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task Register_PasswordInsufficientLength_Return400() {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Abc123!",   // 7 characters
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task Register_PasswordMissingNumerical_Return400() {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Abcdefgh!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task Register_PasswordMissingSpecialCharacter_Return400() {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Abcdefgh123",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task Register_PasswordMissingUppercase_Return400() {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "abcdefgh123!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task Register_Successful_Return201() {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email = $"{GetIsolatedName("user")}@example.com",
            password = "Password1!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
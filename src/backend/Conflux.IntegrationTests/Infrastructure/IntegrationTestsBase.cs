using System.Net;
using System.Net.Http.Json;
using TUnit.AspNetCore;

namespace Conflux.IntegrationTests.Infrastructure;

public abstract class IntegrationTestsBase : WebApplicationTest<WebApplicationFactory, Program> {
    protected async Task CreateUser(HttpClient client, string email, string password) {
        var response = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    protected async Task LoginUser(HttpClient client, string email, string password) {
        var response = await client.PostAsJsonAsync("api/auth/login", new {
            email,
            password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected async Task CreateAndAuthenticateUser(HttpClient client, string email, string password) {
        await CreateUser(client, email, password);
        await LoginUser(client, email, password);
    }
}

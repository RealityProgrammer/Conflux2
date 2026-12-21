using Conflux.Application.Services;
using Conflux.IntegrationTests.Infrastructure;
using NSubstitute;

namespace Conflux.IntegrationTests.Features.Identity.Register;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task Register_DuplicateEmail_Returns400() {
        var client = Factory.CreateClient();

        var email = $"{GetIsolatedName("user")}@example.com";

        using var response1 = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password = "Password1!",
        });

        response1.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response2 = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password = "Password1!",
        });

        // general BadRequest instead of Conflicted
        response2.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Register_Successful_Returns201() {
        var client = Factory.CreateClient();

        var user = await CreateUser(client, 1);

        var sendConfirmationEmailCalls = GlobalFactory.AuthMailServiceMock
            .ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IAuthMailService.SendConfirmationEmail));
            
        sendConfirmationEmailCalls
            .Should()
            .Contain(c => c.GetArguments()[0] as string == user.Email);
    }
}

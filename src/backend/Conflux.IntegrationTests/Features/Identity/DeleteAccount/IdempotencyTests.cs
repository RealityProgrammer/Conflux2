using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conflux.IntegrationTests.Features.Identity.DeleteAccount;

public sealed class IdempotencyTests : IntegrationTestsBase {
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);

        services.AddTransient<IStartupFilter, TestResponseDropStartupFilter>();
    }
    
    [Test]
    public async Task DeleteAccount_MissingIdempotencyKey_ReturnsExpectedResponse() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);

        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        request.Content = JsonContent.Create(new AuthenticateController.DeleteAccountRequest(
            UserAccountDeleteReason.Bugs,
            "Message",
            Guid.NewGuid().ToString()
        ), options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoIdempotencyKeyHeader));
    }

    [Test]
    public async Task DeleteAccount_Idempotency_OnlyCreatesOnce() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        await SetAntiforgeryToken(client);
        
        string idempotencyKey = Guid.NewGuid().ToString();
        
        await new Func<Task>(async () => {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
            SetIdempotencyKey(request, idempotencyKey);
            request.Headers.Add(ResponseDropSimulatingMiddleware.HeaderName, "1");
            request.Content = JsonContent.Create(new AuthenticateController.DeleteAccountRequest(
                UserAccountDeleteReason.Bugs,
                "Message",
                Guid.NewGuid().ToString()
            ), options: DefaultSerializerOptions);
            
            await client.SendAsync(request);
        }).Should().ThrowAsync<HttpRequestException>();

        // resend
        {
            // for some reason, despite the "exception thrown", it stills delete the registration cookie which force
            // us to login again.
            await LoginUser(client, 0);
            
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
            SetIdempotencyKey(request, idempotencyKey);
            request.Content = JsonContent.Create(new AuthenticateController.DeleteAccountRequest(
                UserAccountDeleteReason.Bugs,
                "Message",
                Guid.NewGuid().ToString()
            ), options: DefaultSerializerOptions);
            
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }
        
        await using var dbContext = await CreateDbContext();

        var userId = GetUserId(0);
        var messageCount = await dbContext.UserAccountDeletions
            .Where(m => m.UserId == userId)
            .CountAsync();

        messageCount.Should().Be(1);
    }
}
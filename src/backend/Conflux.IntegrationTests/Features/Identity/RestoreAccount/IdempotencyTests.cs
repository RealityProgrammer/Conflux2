using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conflux.IntegrationTests.Features.Identity.RestoreAccount;

public sealed class IdempotencyTests : IntegrationTestsBase {
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);

        services.AddTransient<IStartupFilter, TestResponseDropStartupFilter>();
    }
    
    [Test]
    public async Task RestoreAccount_MissingIdempotencyKey_ReturnsExpectedResponse() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        string restorePassword = Guid.NewGuid().ToString();

        await DeleteAccount(client, new(
            UserAccountDeleteReason.Bugs,
            "Message",
            restorePassword
        ));

        await LoginUser(client, 0);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/restore-account");
        request.Content = JsonContent.Create(new AuthenticateController.RestoreAccountRequest(
            restorePassword
        ), options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoIdempotencyKeyHeader));
    }
    
    [Test]
    public async Task RestoreAccount_Idempotency_OnlyUpdatesOnce() {
        var utcNow = FakeTimeProvider.GetUtcNow();
        
        var client = Factory.CreateClient();
        var testUser = await QuickSetupUser(client, 0);
        
        string idempotencyKey = Guid.NewGuid().ToString();
        string restorePassword = Guid.NewGuid().ToString();

        await DeleteAccount(client, new(
            UserAccountDeleteReason.Bugs,
            "Message",
            restorePassword
        ));
        
        await LoginUser(client, 0);
        
        await new Func<Task>(async () => {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/restore-account");
            SetIdempotencyKey(request, idempotencyKey);
            request.Headers.Add(ResponseDropSimulatingMiddleware.HeaderName, "1");
            request.Content = JsonContent.Create(new AuthenticateController.RestoreAccountRequest(
                restorePassword
            ), options: DefaultSerializerOptions);
            
            await client.SendAsync(request);
        }).Should().ThrowAsync<HttpRequestException>();

        FakeTimeProvider.Advance(TimeSpan.FromSeconds(15));
        
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/restore-account");
            SetIdempotencyKey(request, idempotencyKey);
            request.Content = JsonContent.Create(new AuthenticateController.RestoreAccountRequest(
                restorePassword
            ), options: DefaultSerializerOptions);
            
            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await using var dbContext = await CreateDbContext();

        var requestEntity = await dbContext.UserAccountDeletions
            .Where(r => r.UserId == testUser.Id)
            .SingleAsync();

        requestEntity.AppliedAt.Should().BeCloseTo(utcNow, TimeSpan.FromMilliseconds(1));
    }
}
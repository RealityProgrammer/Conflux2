using Conflux.Domain;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Identity.DeleteAccount;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task DeleteAccount_AlreadyRequested_Returns409() {
        // setup user
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        await SetAntiforgeryToken(client);
        
        using var request1 = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        SetIdempotencyKey(request1);
        request1.Content = JsonContent.Create(new AuthenticateController.DeleteAccountRequest(
            UserAccountDeleteReason.Bugs,
            "ExtraMessage",
            Guid.NewGuid().ToString()
        ), options: DefaultSerializerOptions);
        
        using var response1 = await client.SendAsync(request1);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        
        // act
        await LoginUser(client, 0);
        
        using var request2 = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        SetIdempotencyKey(request2);
        request2.Content = JsonContent.Create(new AuthenticateController.DeleteAccountRequest(
            UserAccountDeleteReason.Bugs,
            "ExtraMessage",
            Guid.NewGuid().ToString()
        ), options: DefaultSerializerOptions);
        
        using var response2 = await client.SendAsync(request2);
        response2.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
    
    [Test]
    public async Task DeleteAccount_Successfully_ExecutesExpectedWorkflow() {
        // setup user
        var client = Factory.CreateClient();
        var testUser = await QuickSetupUser(client, 0);
        await SetAntiforgeryToken(client);
        
        // act
        string restorationPassword = Guid.NewGuid().ToString();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new AuthenticateController.DeleteAccountRequest(
            UserAccountDeleteReason.Bugs,
            "ExtraMessage",
            restorationPassword
        ), options: DefaultSerializerOptions);

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        // assert
        // user is logged out
        using var authHealthcheckResponse = await client.GetAsync("api/auth-healthcheck");
        authHealthcheckResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        
        // database value updated
        await using var dbContext = await CreateDbContext();

        var requestEntity = await dbContext.UserAccountDeletions
            .Where(r => r.UserId == testUser.Id)
            .SingleAsync();

        requestEntity.Status.Should().Be(UserAccountDeleteStatus.Pending);
        requestEntity.AppliedAt.Should().BeNull();
        requestEntity.Reason.Should().Be(UserAccountDeleteReason.Bugs);
        requestEntity.ExtraMessage.Should().Be("ExtraMessage");
        requestEntity.RestorationPasswordHash.Should().NotBeNullOrWhiteSpace().And.NotBe(restorationPassword);
    }

    [Test]
    public async Task DeleteAccount_DuringGracePeriod_AllowsLogin() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        await SetAntiforgeryToken(client);

        await DeleteAccount(client);

        await LoginUser(client, 0);
    }
    
    [Test]
    public async Task DeleteAccount_AfterGracePeriod_DisallowsLogin() {
        var client = Factory.CreateClient();
        var testUser = await QuickSetupUser(client, 0);
        await SetAntiforgeryToken(client);

        await DeleteAccount(client);

        FakeTimeProvider.Advance(UserAccountDeletion.GracePeriodDuration);

        using var response = await client.PostAsJsonAsync("api/auth/login", new {
            email = testUser.Email,
            password = testUser.Password,
        }, DefaultSerializerOptions);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.InvalidCredentials));
    }
}
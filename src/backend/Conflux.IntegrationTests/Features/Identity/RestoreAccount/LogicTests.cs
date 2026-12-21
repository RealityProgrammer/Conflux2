using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Conflux.IntegrationTests.Features.Identity.RestoreAccount;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task RestoreAccount_NoDeleteRequest_Returns404() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);

        await SetAntiforgeryToken(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/restore-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new AuthenticateController.RestoreAccountRequest(
            Guid.NewGuid().ToString()
        ), options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoPendingAccountDeletion));
    }
    
    [Test]
    public async Task RestoreAccount_IncorrectRestorationPassword_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);

        await DeleteAccount(client, new(UserAccountDeleteReason.Bugs, "Message", "1"));
        await LoginUser(client, 0);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/restore-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new AuthenticateController.RestoreAccountRequest(
            "2"
        ), options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
        
        var jsonElement = apiResponse.Error.Details
            .Should().BeOfType<JsonElement>().Which;

        jsonElement.ValueKind.Should().Be(JsonValueKind.Object);

        var kvp = jsonElement
            .Deserialize<Dictionary<string, string[]>>().Should().ContainSingle()
            .Which;
            
        kvp.Key.Should().Be("restorationPassword");
        kvp.Value.Should().ContainSingle().Which.Should().MatchRegex("[Ii]ncorrect");
    }
    
    [Test]
    public async Task RestoreAccount_Successfully_ExecutesExpectedWorkflow() {
        // setup
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);

        string password = Guid.NewGuid().ToString();
        
        await DeleteAccount(client, new(UserAccountDeleteReason.Bugs, "Message", password));
        var testUser = await LoginUser(client, 0);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/restore-account");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new AuthenticateController.RestoreAccountRequest(
            password
        ), options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(request);
        
        // assert
        // response
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        // no need to inspect the value since it only return the tokens and stuff
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        
        // database
        await using var dbContext = await CreateDbContext();

        var requestEntity = await dbContext.UserAccountDeletions
            .Where(u => u.UserId == testUser.Id)
            .SingleAsync();

        requestEntity.Status.Should().Be(UserAccountDeleteStatus.Canceled);
        requestEntity.AppliedAt.Should().NotBeNull();
    }
}
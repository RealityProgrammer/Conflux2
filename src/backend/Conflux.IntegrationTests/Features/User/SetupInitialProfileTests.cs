using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.User;

public sealed class SetupInitialProfileTests : IntegrationTestsBase {
    [Test]
    public async Task SetNames_Unauthorized_Returns401() {
        var client = Factory.CreateClient();

        using var response = await client.PostAsJsonAsync<object?>("api/users/me/names", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
    
    [Test]
    public async Task SetNames_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();

        await CreateAndAuthenticateUser(client, 1);

        using var response = await client.PostAsJsonAsync<object?>("api/users/me/names", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task SetNames_MissingUserName_Returns403() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        await LoginUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsJsonAsync("api/users/me/names", new {
            displayName = "TestUser",
        }, DefaultSerializerOptions);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
    }
    
    [Test]
    public async Task SetNames_MissingDisplayName_Returns403() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        await LoginUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsJsonAsync("api/users/me/names", new {
            userName = "TestUser",
        }, DefaultSerializerOptions);
        
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ValidationErrorsOccurred));
    }

    [Test]
    public async Task SetNames_Successful_Returns200AndUpdateDatabaseValues() {
        var client = Factory.CreateClient();

        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        var user = await LoginUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsJsonAsync("api/users/me/names", new {
            userName = "TestUser",
            displayName = "TestUser",
        }, DefaultSerializerOptions);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var dbContext = await CreateDbContext();

        var userEntity = await dbContext.Users
            .Where(u => u.Id == user.Id)
            .SingleAsync();
        
        userEntity.UserName.Should().Be("TestUser");
        userEntity.DisplayName.Should().Be("TestUser");
    }
    
    [Test]
    public async Task LockInitialProfile_Unauthorized_Returns401() {
        var client = Factory.CreateClient();
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsJsonAsync<object?>("api/users/me/lock-name", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
    
    [Test]
    public async Task LockInitialProfile_UnverifiedAccount_Returns403() {
        var client = Factory.CreateClient();
        
        await CreateAndAuthenticateUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsync("api/users/me/lock-name", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    
    [Test]
    public async Task LockInitialProfile_Successful_Returns200AndUpdateDatabaseValue() {
        var client = Factory.CreateClient();
        
        await CreateUser(client, 1);
        await VerifyUserAccount(client, 1);
        var user = await LoginUser(client, 1);
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsync("api/users/me/lock-name", null);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        await using var dbContext = await CreateDbContext();

        var userEntity = await dbContext.Users
            .Where(u => u.Id == user.Id)
            .SingleAsync();
        
        userEntity.IsUserNameLocked.Should().Be(true);
    }
}
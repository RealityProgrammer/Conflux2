using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain.Enums;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Conflux.WebApi.Dto;
using HotChocolate;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using System.Collections.Concurrent;
using System.Globalization;

namespace Conflux.IntegrationTests.Infrastructure;

partial class IntegrationTestsBase {
    private readonly ConcurrentDictionary<int, TestUser> _users = new();
    
    private static string GeneratePassword() => $"IntegrationTest_{Guid.NewGuid():D}";
    
    private string GetUserEmail(int index) => $"{GetIsolatedName($"user{index}")}@example.com";
    
    protected TestUser GetUser(int index) {
        return !_users.TryGetValue(index, out var user) ? 
            throw new InvalidOperationException($"User index {index} has not been created yet. Call CreateUser(client, {index}) first.") : 
            user;
    }
    
    protected Guid GetUserId(int index) {
        var user = GetUser(index);

        return user.Id ?? throw new InvalidOperationException($"User index {index} has no id yet. Call LoginUser(client, {index}) first.");
    }
    
    protected async Task<TestUser> CreateUser(HttpClient client, int index) {
        if (_users.ContainsKey(index)) {
            throw new InvalidOperationException($"User index {index} has already been created in this test.");
        }

        var email = GetUserEmail(index);
        var password = GeneratePassword();

        using var response = await client.PostAsJsonAsync("api/auth/register", new {
            email,
            password,
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        return _users[index] = new(email, password);
    }
    
    protected async Task<TestUser> LoginUser(HttpClient client, int index) {
        var user = GetUser(index);

        using var response = await client.PostAsJsonAsync("api/auth/login", new {
            email = user.Email,
            password = user.Password,
        }, DefaultSerializerOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var deserializedResponse = await response.Content
            .ReadFromJsonAsync<ApiResponse<AuthenticateController.LoginResponse>>();

        deserializedResponse.Should().NotBeNull();
        deserializedResponse.Data.Should().NotBeNull();

        var id = deserializedResponse.Data.Authorization.Id;
        return _users[index] = user with { Id = id };
    }

    protected async Task Logout(HttpClient client) {
        using var response = await client.PostAsync("api/auth/logout", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
    
    protected async Task<TestUser> CreateAndAuthenticateUser(HttpClient client, int index) {
        await CreateUser(client, index);
        return await LoginUser(client, index);
    }
    
    protected void UpdateUserPassword(int index, string newPassword) {
        var user = GetUser(index);
        _users[index] = user with { Password = newPassword };
    }
    
    protected async Task<HttpResponseMessage> TryLoginUser(HttpClient client, int index, string? password = null) {
        var user = GetUser(index);
        
        return await client.PostAsJsonAsync("api/auth/login", new {
            email = user.Email,
            password = password ?? user.Password,
        }, DefaultSerializerOptions);
    }
    
    protected async Task VerifyUserAccount(HttpClient client, int index) {
        var user = GetUser(index);

        var token = GlobalFactory.AuthMailServiceMock
            .ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAuthMailService.SendConfirmationEmail))
            .Where(c => c.GetArguments()[0] as string == user.Email)
            .Select(c => (string)c.GetArguments()[1]!)
            .Single();
        
        using var response = await client.PostAsJsonAsync("api/auth/confirm-email", new AuthenticateController.ConfirmEmailRequest(
            user.Email,
            Base64UrlEncoder.Encode(token)
        ), DefaultSerializerOptions);
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task SetUserInitialProfile(HttpClient client, string userName, string? displayName = null) {
        bool hasAntiforgeryToken = client.DefaultRequestHeaders.Contains("X-CSRF-TOKEN");

        if (!hasAntiforgeryToken) {
            await SetAntiforgeryToken(client);
        }
        
        using var setNamesResponse = await client.PostAsJsonAsync("api/users/me/names", new {
            userName = GetIsolatedName(userName),
            displayName = displayName ?? userName,
        }, DefaultSerializerOptions);
        setNamesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        
        using var lockResponse = await client.PostAsync("api/users/me/lock-name", null);
        lockResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        if (!hasAntiforgeryToken) {
            RemoveAntiforgeryToken(client);
        }
    }

    protected async Task<TestUser> QuickSetupUser(HttpClient client, int index, string? userName = null, string? displayName = null) {
        await CreateUser(client, index);
        await VerifyUserAccount(client, index);
        var user = await LoginUser(client, index);
        await SetUserInitialProfile(client, userName ?? $"TestUser{index}", displayName);

        return user;
    }
    
    protected async Task<IReadOnlyList<HttpClient>> QuickSetupUserClients(params IReadOnlyList<int> userIndices) {
        if (userIndices.Count == 0) {
            return [];
        }
        
        HttpClient?[] clients = new HttpClient?[userIndices.Count];
        HashSet<int> initializedUsers = [];

        for (int i = 0; i < userIndices.Count; i++) {
            int userIndex = userIndices[i];
            var client = Factory.CreateClient();
            client.Timeout = Timeout.InfiniteTimeSpan;
            clients[i] = client;

            if (initializedUsers.Add(userIndex)) {
                await QuickSetupUser(client, userIndex);
            } else {
                await LoginUser(client, userIndex);
            }
        }

        return clients!;
    }

    protected static async Task UpdateUserProfile(
        HttpClient client,
        Optional<string> displayName = default,
        Optional<string> pronouns = default,
        Optional<string> biography = default,
        Optional<PresenceStatus> presenceStatus = default,
        Optional<UploadFile?> avatar = default,
        Optional<UploadFile?> banner = default
    ) {
        await SetAntiforgeryToken(client);
        
        using MultipartFormDataContent formContent = new MultipartFormDataContent();

        if (displayName.HasValue) {
            formContent.Add(new StringContent(displayName.Value), "displayName");
        }

        if (pronouns.HasValue) {
            formContent.Add(new StringContent(pronouns.Value), "pronouns");
        }

        if (biography.HasValue) {
            formContent.Add(new StringContent(biography.Value), "biography");
        }

        if (presenceStatus.HasValue) {
            formContent.Add(new StringContent(presenceStatus.Value.ToString()), "manualPresenceStatus");
        }
        
        if (avatar.HasValue) {
            if (avatar.Value is { } file) {
                formContent.Add(new StringContent(nameof(FileOperationType.Set)), "Avatar.Type");
                formContent.Add(new StreamContent(file.Stream), "Avatar.File", file.FileName);
            } else {
                formContent.Add(new StringContent(nameof(FileOperationType.Delete)), "Avatar.Type");
            }
        } else {
            formContent.Add(new StringContent(nameof(FileOperationType.NoMod)), "Avatar.Type");
        }

        if (banner.HasValue) {
            if (banner.Value is { } file) {
                formContent.Add(new StringContent(nameof(FileOperationType.Set)), "Banner.Type");
                formContent.Add(new StreamContent(file.Stream), "Banner.File", file.FileName);
            } else {
                formContent.Add(new StringContent(nameof(FileOperationType.Delete)), "Banner.Type");
            }
        } else {
            formContent.Add(new StringContent(nameof(FileOperationType.NoMod)), "Banner.Type");
        }
        
        using var response = await client.PatchAsync("api/users/me/profile", formContent);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected static async Task DeleteAccount(HttpClient client, AuthenticateController.DeleteAccountRequest? request = null) {
        await SetAntiforgeryToken(client);
        
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "api/auth/delete-account");
        SetIdempotencyKey(httpRequest);
        httpRequest.Content = JsonContent.Create(
            request ?? new(UserAccountDeleteReason.Other, "Test", Guid.NewGuid().ToString()), 
            options: DefaultSerializerOptions
        );
        
        using var response = await client.SendAsync(httpRequest);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected async Task<string> ForgotPassword(HttpClient client, string email) {
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsJsonAsync(
            "api/auth/forgot-password", 
            new AuthenticateController.ForgotPasswordRequest(email),
            DefaultSerializerOptions
        );
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return GlobalFactory.AuthMailServiceMock.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAuthMailService.SendPasswordResetEmail))
            .Where(c => c.GetArguments()[0] as string == email)
            .Select(c => (string)c.GetArguments()[1]!)
            .Last();
    }
}
using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using TUnit.AspNetCore;

namespace Conflux.IntegrationTests.Infrastructure;

public abstract class IntegrationTestsBase : WebApplicationTest<WebApplicationFactory, Program> {
    protected static readonly JsonSerializerOptions DefaultSerializerOptions;
    
    private string BlobKeyPrefix { get; set; } = string.Empty;
    private readonly Dictionary<int, TestUser> _users = new();

    static IntegrationTestsBase() {
        DefaultSerializerOptions = new(JsonSerializerDefaults.Web);
        DefaultSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    }

    protected override void ConfigureTestConfiguration(IConfigurationBuilder config) {
        base.ConfigureTestConfiguration(config);

        BlobKeyPrefix = GetIsolatedName("blob");

        config.AddInMemoryCollection(new Dictionary<string, string?> {
            ["S3:KeyPrefix"] = BlobKeyPrefix,
        });
    }
    
    private static string GeneratePassword() => $"Password1!{Guid.NewGuid():N}";
    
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
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        return _users[index] = new(email, password);
    }
    
    protected async Task<TestUser> LoginUser(HttpClient client, int index) {
        var user = GetUser(index);

        using var response = await client.PostAsJsonAsync("api/auth/login", new {
            email = user.Email,
            password = user.Password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var deserializedResponse = await response.Content
            .ReadFromJsonAsync<ApiResponse<AuthenticateController.LoginResponse>>();

        deserializedResponse.Should().NotBeNull();
        deserializedResponse.Data.Should().NotBeNull();

        var id = deserializedResponse.Data.Authorization.Id;
        return _users[index] = user with { Id = id };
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
        });
    }

    protected static async Task<string> RequestAntiforgeryToken(HttpClient client) {
        using var response = await client.GetAsync("api/csrf/token");
        
        var container = GetCookieContainer(client);
        var csrfCookie = container.GetCookies(client.BaseAddress!)["XSRF-TOKEN"];
        csrfCookie.Should().NotBeNull();

        return csrfCookie.Value;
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
        ));
        
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected async Task SetUserInitialProfile(HttpClient client, string userName, string? displayName = null) {
        using var setNamesResponse = await client.PostAsJsonAsync("api/users/me/names", new {
            userName = $"{GetIsolatedName("user")}_{userName}",
            displayName = displayName ?? userName,
        });
        setNamesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        
        using var lockResponse = await client.PostAsync("api/users/me/lock-name", null);
        lockResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected async Task<TestUser> QuickSetupUser(HttpClient client, int index, string userName, string? displayName = null) {
        await CreateUser(client, index);
        await VerifyUserAccount(client, index);
        var user = await LoginUser(client, index);
        await SetUserInitialProfile(client, userName, displayName);

        return user;
    }

    protected static async Task<(Guid RequestId, string CsrfToken)> SendFriendRequest(HttpClient client, Guid recipientId, string? csrfToken = null) {
        csrfToken ??= await RequestAntiforgeryToken(client);
            
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/friend-requests");
        request.Content = JsonContent.Create(new FriendRequestController.SendRequest(recipientId));
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
            
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<SendFriendRequestResult>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();
        apiResponse.Data.RelationshipStatus.Should().Be(UserRelationshipStatus.OutcomingRequest);

        Guid requestId = apiResponse.Data.FriendRequestId;
        
        return (requestId, csrfToken);
    }

    protected static async Task<string> CancelFriendRequest(HttpClient client, Guid requestId, string? csrfToken = null) {
        csrfToken ??= await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/cancel");
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
        using var response = await client.SendAsync(request);
            
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return csrfToken;
    }
    
    protected static async Task<string> RejectFriendRequest(HttpClient client, Guid requestId, string? csrfToken = null) {
        csrfToken ??= await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/reject");
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return csrfToken;
    }

    protected static async Task<string> AcceptFriendRequest(HttpClient client, Guid requestId, string? csrfToken = null) {
        csrfToken ??= await RequestAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/friend-requests/{requestId}/accept");
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
            
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return csrfToken;
    }

    protected static CookieContainer GetCookieContainer(HttpClient client) {
        var handlerField = 
            typeof(HttpMessageInvoker).GetField("_handler", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("Could not locate HttpMessageInvoker._handler via reflection (Unsupported System.Net.Http version?).");

        var handler = (HttpMessageHandler?)handlerField.GetValue(client)
                      ?? throw new InvalidOperationException("Handler of provided HttpClient is null.");

        var chain = new List<string>();

        while (handler is not null) {
            chain.Add(handler.GetType().FullName ?? handler.GetType().Name);

            if (handler is CookieContainerHandler cookieContainerHandler) {
                return cookieContainerHandler.Container;
            }

            handler = (handler as DelegatingHandler)?.InnerHandler;
        }

        throw new InvalidOperationException(
            $"No {nameof(CookieContainerHandler)} was found in the HttpClient handler pipeline. " +
            $"Ensure the client is created with Factory.CreateClient() and WebApplicationFactoryClientOptions.HandleCookies = true" +
            $"({string.Join(" -> ", chain)}).");
    }

    protected async Task<HubConnection> CreateHubConnection(
        HttpClient? authenticatedClient = null
    ) {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Factory.Server.BaseAddress, "/hub"), options => {
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();

                options.WebSocketFactory = async (context, ct) => {
                    var wsClient = Factory.Server.CreateWebSocketClient();
                    return await wsClient.ConnectAsync(context.Uri, ct);
                };

                if (authenticatedClient is not null) {
                    var container = GetCookieContainer(authenticatedClient);
                    var cookies = container.GetCookies(Factory.Server.BaseAddress);

                    if (cookies.Count > 0) {
                        options.Headers.Add("Cookie", string.Join("; ", cookies.Select(c => $"{c.Name}={c.Value}")));
                    }
                }
            })
            .Build();

        await connection.StartAsync();
        connection.State.Should().Be(HubConnectionState.Connected);
        
        return connection;
    }

    protected async Task<ApplicationDbContext> CreateVerificationDbContext() {
        var dbContextFactory = Factory.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        return await dbContextFactory.CreateDbContextAsync();
    }
    
    [After(HookType.Test)]
    public async Task CleanupBlobStoragePrefixAsync() {
        if (!string.IsNullOrWhiteSpace(BlobKeyPrefix)) {
            await GlobalFactory.Garage.DeleteByPrefixAsync(BlobKeyPrefix);
        }
    }
    
    protected sealed record TestUser(string Email, string Password, string? UserName = null, Guid? Id = null);
}
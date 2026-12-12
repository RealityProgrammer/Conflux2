using Conflux.Domain;
using Conflux.Domain.Converters;
using Conflux.Infrastructure;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using TUnit.AspNetCore;
using Microsoft.Extensions.Time.Testing;
using System.Text.Json.Serialization.Metadata;

namespace Conflux.IntegrationTests.Infrastructure;

public abstract partial class IntegrationTestsBase : WebApplicationTest<WebApplicationFactory, Program> {
    protected static readonly JsonSerializerOptions DefaultSerializerOptions;
    
    private string BlobKeyPrefix { get; set; } = string.Empty;

    protected FakeTimeProvider FakeTimeProvider { get; } = new(DateTimeOffset.UtcNow);
    
    static IntegrationTestsBase() {
        DefaultSerializerOptions = new(JsonSerializerDefaults.Web);
        DefaultSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        DefaultSerializerOptions.Converters.Add(new OptionalConverterFactory());
        
        var existingResolver = DefaultSerializerOptions.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver();
        DefaultSerializerOptions.TypeInfoResolver = existingResolver.WithAddedModifier(static typeInfo => {
            if (typeInfo.Kind != JsonTypeInfoKind.Object) return;

            foreach (var prop in typeInfo.Properties) {
                Type propType = prop.PropertyType;
                
                if (propType.IsGenericType && propType.GetGenericTypeDefinition() == typeof(Optional<>)) {
                    prop.ShouldSerialize = static (_, value) => value is IOptional { HasValue: true };
                }
            }
        });
    }

    protected override void ConfigureTestConfiguration(IConfigurationBuilder config) {
        base.ConfigureTestConfiguration(config);

        BlobKeyPrefix = GetIsolatedName("blob");

        config.AddInMemoryCollection(new Dictionary<string, string?> {
            ["S3:KeyPrefix"] = BlobKeyPrefix,
        });
    }
    
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);

        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(FakeTimeProvider);
    }

    private static CookieContainer GetCookieContainer(HttpClient client) {
        var handlerField = 
            typeof(HttpMessageInvoker).GetField("_handler", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("Could not locate HttpMessageInvoker._handler via reflection (Unsupported System.Net.Http version?).");

        var handler = (HttpMessageHandler?)handlerField.GetValue(client)
                      ?? throw new InvalidOperationException("Handler of provided HttpClient is null.");

        var chain = new List<string>();

        while (handler != null) {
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

    protected HubConnection BuildHubConnection(
        HttpClient? authenticatedClient = null
    ) {
        return new HubConnectionBuilder()
            .WithUrl(new Uri(Factory.Server.BaseAddress, "/hub"), options => {
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();

                options.WebSocketFactory = async (context, ct) => {
                    var wsClient = Factory.Server.CreateWebSocketClient();
                    return await wsClient.ConnectAsync(context.Uri, ct);
                };

                if (authenticatedClient != null) {
                    var container = GetCookieContainer(authenticatedClient);
                    var cookies = container.GetCookies(Factory.Server.BaseAddress);

                    if (cookies.Count > 0) {
                        options.Headers.Add("Cookie", string.Join("; ", cookies.Select(c => $"{c.Name}={c.Value}")));
                    }
                }
            })
            .AddJsonProtocol(options => {
                options.PayloadSerializerOptions = DefaultSerializerOptions;
            })
            .ConfigureLogging(builder => {
                builder.SetMinimumLevel(LogLevel.Trace);
            })
            .Build();
    }

    protected static async Task StartHubConnection(HubConnection connection, HttpClient? authenticatedClient = null) {
        var readyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On(nameof(IConfluxClient.Connected), () => {
            readyTcs.TrySetResult();
        });
        
        await connection.StartAsync();
        
        connection.State.Should().Be(HubConnectionState.Connected);
        connection.ConnectionId.Should().NotBeNullOrWhiteSpace();

        Func<Task> task = () => readyTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "successful connection should publish Connected");

        authenticatedClient?.DefaultRequestHeaders.Add("X-SignalR-Connection-Id", connection.ConnectionId);
    }

    protected async Task<ApplicationDbContext> CreateDbContext() {
        var dbContextFactory = Factory.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        var dbContext = await dbContextFactory.CreateDbContextAsync();
        dbContext.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        
        return dbContext;
    }
    
    [After(HookType.Test)]
    public async Task CleanupBlobStoragePrefixAsync() {
        if (!string.IsNullOrWhiteSpace(BlobKeyPrefix)) {
            await GlobalFactory.Garage.DeleteByPrefixAsync(BlobKeyPrefix);
        }
    }
    
    protected sealed record TestUser(string Email, string Password, Guid? Id = null);
}
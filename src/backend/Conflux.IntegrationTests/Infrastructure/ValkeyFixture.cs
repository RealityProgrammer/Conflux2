using Testcontainers.Redis;
using TUnit.Core.Interfaces;

namespace Conflux.IntegrationTests.Infrastructure;

internal sealed class ValkeyFixture : IAsyncInitializer, IAsyncDisposable {
    public RedisContainer Container => field ??= new RedisBuilder("valkey/valkey:9.2.0-alpine3.24").Build();
    
    public async Task InitializeAsync() => await Container.StartAsync();

    public async ValueTask DisposeAsync() => await Container.DisposeAsync();
}
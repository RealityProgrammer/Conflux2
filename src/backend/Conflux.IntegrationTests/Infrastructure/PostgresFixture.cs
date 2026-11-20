using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace Conflux.IntegrationTests.Infrastructure;

internal sealed class PostgresFixture : IAsyncInitializer, IAsyncDisposable {
    public PostgreSqlContainer Container => field ??= new PostgreSqlBuilder("postgres:18.6-alpine3.24").Build();

    public async Task InitializeAsync() => await Container.StartAsync();

    public async ValueTask DisposeAsync() => await Container.DisposeAsync();
}
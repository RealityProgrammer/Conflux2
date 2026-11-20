using Conflux.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace Conflux.IntegrationTests.Infrastructure;

public sealed class PostgresFixture : IAsyncInitializer, IAsyncDisposable {
    public PostgreSqlContainer Container => field ??= new PostgreSqlBuilder("postgres:18.6-alpine3.24").Build();

    public async Task InitializeAsync() {
        await Container.StartAsync();
        
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(Container.GetConnectionString())
            .Options;

        await using var dbContext = new ApplicationDbContext(options);
        await dbContext.Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync() => await Container.DisposeAsync();
}
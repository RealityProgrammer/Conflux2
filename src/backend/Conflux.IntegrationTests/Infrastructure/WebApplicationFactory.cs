using Microsoft.Extensions.Configuration;
using TUnit.AspNetCore;

namespace Conflux.IntegrationTests.Infrastructure;

internal sealed class WebApplicationFactory : TestWebApplicationFactory<Program> {
    [ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
    public PostgresFixture Postgres { get; set; } = null!;
    
    [ClassDataSource<ValkeyFixture>(Shared = SharedType.PerTestSession)]
    public ValkeyFixture Valkey { get; set; } = null!;
    
    protected override void ConfigureStartupConfiguration(IConfigurationBuilder builder) {
        // configure here
        builder.AddInMemoryCollection(new Dictionary<string, string?> {
            ["ConnectionStrings:Database"] = Postgres.Container.GetConnectionString(),
            ["ConnectionStrings:Valkey"] = Valkey.Container.GetConnectionString(),
            ["Jwt:Issuer"] = "Conflux Integration Tests",
            ["Jwt:Audience"] = "Conflux Integration Tests",
            ["Jwt:Secret"] = "INSERT_SOME_RANDOM_STRING_HERE_ONLY_USED_FOR_INTEGRATION_TESTS_AND_NOT_USED_BY_PRODUCTION",
        });
    }
}
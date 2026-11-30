using Conflux.Application.Services;
using Conflux.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using TUnit.AspNetCore;

namespace Conflux.IntegrationTests.Infrastructure;

public sealed class WebApplicationFactory : TestWebApplicationFactory<Program> {
    [ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
    public PostgresFixture Postgres { get; set; } = null!;
    
    [ClassDataSource<ValkeyFixture>(Shared = SharedType.PerTestSession)]
    public ValkeyFixture Valkey { get; set; } = null!;

    [ClassDataSource<GarageFixture>(Shared = SharedType.PerTestSession)]
    public GarageFixture Garage { get; set; } = null!;
    
    public IEmailQueue EmailQueueMock { get; }
    
    public IAuthMailService AuthMailServiceMock { get; }

    public WebApplicationFactory() {
        EmailQueueMock = Substitute.For<IEmailQueue>();
        
        AuthMailServiceMock = Substitute.For<IAuthMailService>();
        AuthMailServiceMock.SendConfirmationEmail(Arg.Any<string>(), Arg.Any<string>()).Returns(Result.Success());
        AuthMailServiceMock.SendPasswordResetEmail(Arg.Any<string>(), Arg.Any<string>()).Returns(Result.Success());
    }
    
    protected override void ConfigureStartupConfiguration(IConfigurationBuilder builder) {
        // configure here
        builder.AddInMemoryCollection(new Dictionary<string, string?> {
            ["Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command"] = "Warning",
            ["Logging:LogLevel:Microsoft.AspNetCore.Signal"] = "Warning",
            ["Logging:LogLevel:Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware"] = "Warning",
            
            ["ConnectionStrings:Database"] = Postgres.Container.GetConnectionString(),
            ["ConnectionStrings:Valkey"] = Valkey.Container.GetConnectionString(),
            ["Jwt:Issuer"] = "Conflux Integration Tests",
            ["Jwt:Audience"] = "Conflux Integration Tests",
            ["Jwt:Secret"] = "INSERT_SOME_RANDOM_STRING_HERE_ONLY_USED_FOR_INTEGRATION_TESTS_AND_NOT_USED_BY_PRODUCTION",
            ["S3:Endpoint"] = Garage.ServiceUrl,
            ["S3:PreSignEndpoint"] = Garage.ServiceUrl,
            ["S3:AccessKey"] = Garage.AccessKey,
            ["S3:SecretKey"] = Garage.SecretKey,
            ["S3:Region"] = Garage.Region,
            ["S3:BucketName"] = Garage.BucketName,
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) {
        builder.ConfigureTestServices(services => {
            services.RemoveAll<IHostedService>();   // remove all background workers
            services.RemoveAll<IEmailQueue>().AddSingleton(EmailQueueMock); // mock the email queue.
            services.RemoveAll<IAuthMailService>().AddSingleton(AuthMailServiceMock); // mock the auth mail service.
        });
    }
}
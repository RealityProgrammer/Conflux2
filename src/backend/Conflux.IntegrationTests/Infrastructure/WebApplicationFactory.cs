using Conflux.Application.Options;
using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Security.Cryptography;
using System.Text;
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
            ["Logging:LogLevel:Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware"] = "Information",
            ["Microsoft.AspNetCore.SignalR"] = "Debug",
            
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

            // replace Argon2 hasher with fast SHA256 for faster test
            services.RemoveAll<IPasswordHasher<ApplicationUser>>()
                .AddSingleton<IPasswordHasher<ApplicationUser>, FastTestPasswordHasher>();
        });
    }
}

file sealed class FastTestPasswordHasher(IOptions<JwtOptions> jwtOptions) : IPasswordHasher<ApplicationUser> {
    private readonly byte[] Keys = Encoding.UTF8.GetBytes(jwtOptions.Value.Secret);

    public string HashPassword(ApplicationUser user, string password) {
        var bytes = HMACSHA256.HashData(Keys, Encoding.UTF8.GetBytes(password));
        return $"test-hmacsha256:{string.Concat(bytes.Select(b => b.ToString("x2")))}";
    }

    public PasswordVerificationResult VerifyHashedPassword(ApplicationUser user, string hashedPassword, string providedPassword) {
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(hashedPassword),
            Encoding.UTF8.GetBytes(HashPassword(user, providedPassword))
        ) ? PasswordVerificationResult.Success : PasswordVerificationResult.Failed;
    }
}
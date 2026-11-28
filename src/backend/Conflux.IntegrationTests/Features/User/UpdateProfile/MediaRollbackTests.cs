using Conflux.Application.Services;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.Domain.Repositories;
using Conflux.Infrastructure.Repositories;
using Conflux.TestCommon.Attributes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Reflection;

namespace Conflux.IntegrationTests.Features.User.UpdateProfile;

[Category(nameof(UpdateProfile)), CategoryPrefixDisplayName]
public sealed class MediaRollbackTests : TestsBase {
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);

        services.RemoveAll<IUserRepository>();
        services.AddScoped<UserRepository>();

        services.AddScoped<IUserRepository>(sp => new FaultyUserRepository(sp.GetRequiredService<UserRepository>()));
    }
    
    // TODO: Figure out how to make FaultyUserRepository throws exception after uploading to test overwriting.
    
    [Test]
    public async Task DeleteAvatar_WhenRepositoryThrows_RetainFileAndDatabaseValue() {
        var client = Factory.CreateClient();
        await using var scope = Factory.Services.CreateAsyncScope();
        
        var mediaService = scope.ServiceProvider.GetRequiredService<IUserMediaService>();
        var dbContext = await CreateVerificationDbContext();
        
        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");
        
        await using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png")!;

        using MultipartFormDataContent uploadContent = new();
        AddMediaUpdateContent(uploadContent, stream, default);
        using var response = await client.PatchAsync("api/users/me/profile", uploadContent);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        (await mediaService.HasAvatar(user.Id!.Value, CancellationToken.None)).Should().BeTrue();
        
        using MultipartFormDataContent deleteContent = new();
        AddMediaUpdateContent(deleteContent, new(null), default);
        var deleteResponse = await client.PatchAsync("api/users/me/profile", deleteContent);

        deleteResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        
        (await mediaService.HasAvatar(user.Id!.Value, CancellationToken.None)).Should().BeTrue();
        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.AvatarVersion.Should().Be(1);
    }
    
    [Test]
    public async Task DeleteBanner_WhenRepositoryThrows_RetainFileAndDatabaseValue() {
        var client = Factory.CreateClient();
        await using var scope = Factory.Services.CreateAsyncScope();
        
        var mediaService = scope.ServiceProvider.GetRequiredService<IUserMediaService>();
        var dbContext = await CreateVerificationDbContext();
        
        await CreateUser(client, 1);
        await ConfirmUserEmail(client, 1);
        var user = await LoginUser(client, 1);
        await SetUserInitialProfile(client, "TestUser");

        await using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Conflux.IntegrationTests.Resources.160x90.png")!;

        using MultipartFormDataContent uploadContent = new();
        AddMediaUpdateContent(uploadContent, default, stream);
        using var response = await client.PatchAsync("api/users/me/profile", uploadContent);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        (await mediaService.HasBanner(user.Id!.Value, CancellationToken.None)).Should().BeTrue();
        
        using MultipartFormDataContent deleteContent = new();
        AddMediaUpdateContent(deleteContent, default, new(null));
        var deleteResponse = await client.PatchAsync("api/users/me/profile", deleteContent);

        deleteResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        
        (await mediaService.HasBanner(user.Id!.Value, CancellationToken.None)).Should().BeTrue();
        var userEntity = await dbContext.Users.Where(u => u.Id == user.Id).FirstOrDefaultAsync();
        userEntity.Should().NotBeNull();
        userEntity.BannerVersion.Should().Be(1);
    }
}

file sealed class FaultyUserRepository(
    UserRepository inner
) : IUserRepository {
    public IQueryable<ApplicationUser> AsQueryable() => inner.AsQueryable();
    
    public void Add(ApplicationUser value) {
        inner.Add(value);
    }

    public Task<Result<UserIdentityProfileDto>> GetIdentityProfile(Guid userId, CancellationToken cancellationToken = default) =>
        inner.GetIdentityProfile(userId, cancellationToken);

    public Task<List<UserIdentityProfileDto>> GetIdentityProfiles(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
        inner.GetIdentityProfiles(userIds, cancellationToken);

    public Task<int?> IncrementAvatarVersion(Guid userId, CancellationToken cancellationToken = default) =>
        inner.IncrementAvatarVersion(userId, cancellationToken);

    public Task<bool> DeleteAvatarVersion(Guid userId, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Simulating possible exception thrown.");

    public Task<int?> IncrementBannerVersion(Guid userId, CancellationToken cancellationToken = default) =>
        inner.IncrementBannerVersion(userId, cancellationToken);

    public Task<bool> DeleteBannerVersion(Guid userId, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Simulating possible exception thrown.");

    public Task<Result<PresenceStatus>> GetManualPresenceStatus(Guid userId, CancellationToken cancellationToken = default) =>
        inner.GetManualPresenceStatus(userId, cancellationToken);

    public Task<int> AnonymizeUsers(IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default) =>
        inner.AnonymizeUsers(userIds, cancellationToken);
}
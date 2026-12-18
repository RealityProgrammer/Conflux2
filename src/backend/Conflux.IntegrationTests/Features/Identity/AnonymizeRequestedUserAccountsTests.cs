using Conflux.Application.Dto;
using Conflux.Application.Features.Identity;
using Conflux.Application.Services;
using Conflux.Domain.Entities;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Conflux.IntegrationTests.Features.Identity;

public sealed class AnonymizeRequestedUserAccountsTests : IntegrationTestsBase {
    [Test]
    public async Task AnonymizeRequestedUserAccounts_GracePeriod_NotAnonymizeUser() {
        var client = Factory.CreateClient();
        var testUser = await QuickSetupUser(client, 0);

        await DeleteAccount(client);

        using var serviceScope = Factory.Services.CreateScope();
        var mediatorSender = serviceScope.ServiceProvider.GetRequiredService<ISender>();
        await mediatorSender.Send(new AnonymizeRequestedUserAccountsCommand());

        await using var dbContext = await CreateDbContext();
        var user = await dbContext.Users
            .Where(u => u.Id == testUser.Id)
            .SingleAsync();

        user.DeletedAt.Should().BeNull();
    }
    
    [Test]
    public async Task AnonymizeRequestedUserAccounts_Successful_CleanExpectedItems() {
        var client = Factory.CreateClient();
        var testUser = await QuickSetupUser(client, 0);

        await using var avatarStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        avatarStream.Should().NotBeNull();
        
        await using var bannerStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.160x90.png");
        bannerStream.Should().NotBeNull();
        
        await UpdateUserProfile(
            client,
            pronouns: "Deez/nuts",
            biography: "Bio",
            avatar: new UploadFile("avatar.png", avatarStream), 
            banner: new UploadFile("banner.png", bannerStream)
        );
        
        await DeleteAccount(client);
        
        FakeTimeProvider.Advance(UserAccountDeletion.GracePeriodDuration);

        using var serviceScope = Factory.Services.CreateScope();
        var mediatorSender = serviceScope.ServiceProvider.GetRequiredService<ISender>();
        await mediatorSender.Send(new AnonymizeRequestedUserAccountsCommand());

        await using var dbContext = await CreateDbContext();
        var userEntity = await dbContext.Users
            .Where(u => u.Id == testUser.Id)
            .SingleAsync();

        userEntity.DeletedAt.Should().NotBeNull();
        userEntity.AvatarVersion.Should().BeNull();
        userEntity.BannerVersion.Should().BeNull();
        userEntity.Biography.Should().BeNull();
        userEntity.Pronouns.Should().BeNull();
        
        var requestEntity = await dbContext.UserAccountDeletions
            .Where(u => u.UserId == testUser.Id)
            .SingleAsync();

        requestEntity.AppliedAt.Should().NotBeNull();
        requestEntity.Status.Should().Be(UserAccountDeleteStatus.Deleted);

        var userMediaService = serviceScope.ServiceProvider.GetRequiredService<IUserMediaService>();
        (await userMediaService.HasAvatar(testUser.Id!.Value)).Should().BeFalse();
        (await userMediaService.HasBanner(testUser.Id!.Value)).Should().BeFalse();
    }
}
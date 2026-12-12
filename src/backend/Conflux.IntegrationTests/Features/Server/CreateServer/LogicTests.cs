using Conflux.Application.Dto;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace Conflux.IntegrationTests.Features.Server.CreateServer;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task CreateServer_Successful_ExecutesExpectedWorkflow() {
        var client1 = Factory.CreateClient();
        var client2 = Factory.CreateClient();   // same user, different client to test multiple connection devices
        
        await QuickSetupUser(client1, 1);

        var testUser = await LoginUser(client2, 1);

        await using var hub1 = BuildHubConnection(client1);
        
        TaskCompletionSource<CreatedServerEvent> eventReceived1 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hub1.On<CreatedServerEvent>(nameof(IConfluxClient.CreatedServer), @event => {
            eventReceived1.TrySetResult(@event);
        });
        
        await StartHubConnection(hub1, client1);
        
        await using var hub2 = BuildHubConnection(client2);
        
        TaskCompletionSource<CreatedServerEvent> eventReceived2 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hub2.On<CreatedServerEvent>(nameof(IConfluxClient.CreatedServer), @event => {
            eventReceived2.TrySetResult(@event);
        });
        
        await StartHubConnection(hub2, client2);
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();
        
        ServerIdentityDto serverDto = await CreateServer(client1, "TestServer", new("avatar.png", stream));
        
        serverDto.Name.Should().Be("TestServer");
        serverDto.AvatarVersion.Should().Be(1);

        Func<Task> task1 = () => eventReceived1.Task;
        await task1.Should().NotCompleteWithinAsync(3.Seconds(), "client who triggered CreateServer should not received CreatedServer event");
        
        Func<Task> task2 = () => eventReceived2.Task;
        await task2.Should().CompleteWithinAsync(3.Seconds(), "client who not triggered CreateServer should received CreatedServer event");
        
        eventReceived2.Task.Result.Server.Id.Should().Be(serverDto.Id);

        await using var dbContext = await CreateDbContext();

        var serverEntity = await dbContext.CommunityServers
            .Where(s => s.Id == serverDto.Id)
            .Include(s => s.OwnerUser)
            .Include(s => s.Members)
            .Include(s => s.Roles)
            .ThenInclude(s => s.Members)
            .SingleAsync();

        serverEntity.Name.Should().Be("TestServer");
        serverEntity.AvatarVersion.Should().Be(1);
        serverEntity.OwnerUser.Id.Should().Be(testUser.Id!.Value);
        serverEntity.Members.Should().ContainSingle().Which.UserId.Should().Be(testUser.Id!.Value);

        var ownerRole = serverEntity.Roles.Single(r => r.SpecialRoleType == SpecialRoleType.Owner);
        ownerRole.Members.Should().ContainSingle().Which.UserId.Should().Be(testUser.Id!.Value);
        
        var defaultRole = serverEntity.Roles.Single(r => r.SpecialRoleType == SpecialRoleType.Default);
        defaultRole.Members.Should().BeEmpty();
    }
}
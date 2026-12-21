using Conflux.Domain;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class DeleteChannelTests : IntegrationTestsBase {
    [Test]
    public async Task DeleteChannel_NoChannel_Returns404() {
        // setup
        var clients = await QuickSetupUserClients(0, 0);
        var serverDto = await CreateServer(clients[0], "TestServer");
        
        // act
        using var response = await clients[0].DeleteAsync($"api/communities/{serverDto.Id}/channels/{Guid.Empty}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Cc]hannel");
    }
    
    [Test]
    public async Task DeleteChannelCategory_InsufficientPermissions_Returns403() {
        // setup
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var channelDto = await CreateChannel(clients[0], serverDto.Id, new("Category", ChannelType.Text, null));
        
        // act
        using var response = await clients[1].DeleteAsync($"api/communities/{serverDto.Id}/channels/{channelDto.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("permission");
    }

    [Test]
    public async Task DeleteChannel_Successful_ExecutesExpectedWorkflow() {
        // setup
        var clients = await QuickSetupUserClients(0, 0);
        var serverDto = await CreateServer(clients[0], "TestServer");
        var channelDto = await CreateChannel(clients[0], serverDto.Id, new("Channel", ChannelType.Text, null));

        await using var hub = BuildHubConnection(clients[1]);

        TaskCompletionSource<ServerChannelDeletedEvent> eventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<ServerChannelDeletedEvent>(nameof(IConfluxClient.ServerChannelDeleted), @event => {
            eventTcs.TrySetResult(@event);
        });

        await StartHubConnection(hub);
        
        // act
        using var response = await clients[0].DeleteAsync($"api/communities/{serverDto.Id}/channels/{channelDto.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Func<Task> task = () => eventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "DeleteChannel should publish ServerChannelDeleted");
        
        // database
        await using var dbContext = await CreateDbContext();
        
        // TODO: Archive channel and soft-delete channel testing
        bool hasChannel = await dbContext.Channels
            .Where(c => c.Id == channelDto.Id)
            .AnyAsync();

        hasChannel.Should().BeFalse();
    }
}
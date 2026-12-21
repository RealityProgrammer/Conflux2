using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class DeleteChannelCategoryTests : IntegrationTestsBase {
    [Test]
    public async Task DeleteChannelCategory_NoChannel_Returns404() {
        // setup
        var clients = await QuickSetupUserClients(0, 0);
        var serverDto = await CreateServer(clients[0], "TestServer");
        
        // act
        using var response = await clients[0].DeleteAsync($"api/communities/{serverDto.Id}/channel-categories/{Guid.Empty}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Cc]ategory");
    }
    
    [Test]
    public async Task DeleteChannelCategory_InsufficientPermissions_Returns403() {
        // setup
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        var categoryDto = await CreateChannelCategory(clients[0], serverDto.Id, new("Category"));
        
        // act
        using var response = await clients[1].DeleteAsync($"api/communities/{serverDto.Id}/channel-categories/{categoryDto.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("permission");
    }

    [Test]
    public async Task DeleteChannelCategory_Successful_ExecutesExpectedWorkflow() {
        // setup
        var clients = await QuickSetupUserClients(0, 0);
        var serverDto = await CreateServer(clients[0], "TestServer");
        var categoryDto = await CreateChannelCategory(clients[0], serverDto.Id, new("Category"));
        
        await using var hub = BuildHubConnection(clients[1]);

        TaskCompletionSource<ServerChannelCategoryDeletedEvent> eventTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<ServerChannelCategoryDeletedEvent>(nameof(IConfluxClient.ServerChannelCategoryDeleted), @event => {
            eventTcs.TrySetResult(@event);
        });

        await StartHubConnection(hub);
        
        // act
        using var response = await clients[0].DeleteAsync($"api/communities/{serverDto.Id}/channel-categories/{categoryDto.Id}");
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        
        Func<Task> task = () => eventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "DeleteChannelCategory should publish ServerChannelCategoryDeleted");
        
        // database
        await using var dbContext = await CreateDbContext();
        
        bool hasCategory = await dbContext.ChannelCategories
            .Where(c => c.Id == categoryDto.Id)
            .AnyAsync();

        hasCategory.Should().BeFalse();
    }
}
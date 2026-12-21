using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server.CreateChannelCategory;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task CreateChannelCategory_NoServer_Returns404() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        await SetAntiforgeryToken(client);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{Guid.Empty}/channel-categories");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(
            new ChannelCategoryController.CreateChannelCategoryRequest("Category"), 
            options: DefaultSerializerOptions
        );
        
        using var response = await client.SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Ss]erver");
    }
    
    [Test]
    public async Task CreateChannelCategory_InsufficientPermissions_Returns403() {
        // setup
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channel-categories");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(
            new ChannelCategoryController.CreateChannelCategoryRequest("Category"),
            options: DefaultSerializerOptions
        );
        
        using var response = await clients[1].SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.Forbidden));
        apiResponse.Error.Message.Should().Contain("permission");
    }
    
    [Test]
    public async Task CreateChannelCategory_Successful_ExecutesExpectedWorkflow() {
        // setup user and server
        var clients = await QuickSetupUserClients(0, 0);
        var serverDto = await CreateServer(clients[0], "TestServer");

        await using var hub = BuildHubConnection(clients[1]);

        var eventTcs = new TaskCompletionSource<ServerChannelCategoryCreatedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<ServerChannelCategoryCreatedEvent>(nameof(IConfluxClient.ServerChannelCategoryCreated), @event => {
            eventTcs.TrySetResult(@event);
        });
        
        await StartHubConnection(hub);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channel-categories");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(
            new ChannelCategoryController.CreateChannelCategoryRequest("Category"), 
            options: DefaultSerializerOptions
        );
        
        using var response = await clients[0].SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ChannelCategoryIdentityDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        Func<Task> task = () => eventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "CreateChannelCategory should publish ServerChannelCategoryCreated to other clients");
        
        var categoryDto = apiResponse.Data;
        
        categoryDto.Name.Should().Be("Category");
        
        await using var dbContext = await CreateDbContext();
        var categoryEntity = await dbContext.ChannelCategories
            .Where(c => c.Id == categoryDto.Id)
            .Include(c => c.Channels)
            .SingleAsync();
        
        categoryEntity.CommunityServerId.Should().Be(serverDto.Id);
        categoryEntity.Name.Should().Be("Category");
        categoryEntity.Channels.Should().BeEmpty();
    }
}
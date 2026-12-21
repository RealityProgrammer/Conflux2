using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server.CreateChannel;

public sealed class LogicTests : IntegrationTestsBase {
    [Test]
    public async Task CreateChannel_NoServer_Returns404() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        await SetAntiforgeryToken(client);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{Guid.Empty}/channels");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(
            new ChannelController.CreateChannelRequest("Channel", ChannelType.Text, null), 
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
    public async Task CreateChannel_NoCategory_Returns404() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        var serverDto = await CreateServer(client, "TestServer");
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channels");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(
            new ChannelController.CreateChannelRequest("Channel", ChannelType.Text, Guid.Empty), 
            options: DefaultSerializerOptions
        );
        
        using var response = await client.SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Cc]ategory");
    }

    [Test]
    public async Task CreateChannel_InsufficientPermissions_Returns403() {
        // setup
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channels");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(
            new ChannelController.CreateChannelRequest("Channel", ChannelType.Text, null), 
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
    [Arguments(ChannelType.Text), Arguments(ChannelType.Voice)]
    public async Task CreateChannel_Successful_ExecutesExpectedWorkflow(ChannelType channelType) {
        // setup user and server
        var clients = await QuickSetupUserClients(0, 0);
        var serverDto = await CreateServer(clients[0], "TestServer");

        await using var hub = BuildHubConnection(clients[1]);

        var eventTcs = new TaskCompletionSource<ServerChannelCreatedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<ServerChannelCreatedEvent>(nameof(IConfluxClient.ServerChannelCreated), @event => {
            eventTcs.TrySetResult(@event);
        });
        
        await StartHubConnection(hub);
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channels");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(
            new ChannelController.CreateChannelRequest("Channel", channelType, null), 
            options: DefaultSerializerOptions
        );
        
        using var response = await clients[0].SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerChannelIdentityDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        Func<Task> task = () => eventTcs.Task;
        await task.Should().CompleteWithinAsync(3.Seconds(), "CreateChannel should publish ServerChannelCreated to other clients");
        
        var channelDto = apiResponse.Data;
        
        channelDto.Name.Should().Be("Channel");
        channelDto.ChannelType.Should().Be(channelType);
        
        await using var dbContext = await CreateDbContext();
        var channelEntity = await dbContext.Channels
            .Where(c => c.Id == channelDto.Id)
            .SingleAsync();
        
        channelEntity.CommunityServerId.Should().Be(serverDto.Id);
        channelEntity.Name.Should().Be("Channel");
        channelEntity.CommunityServerId.Should().Be(serverDto.Id);
        channelEntity.Type.Should().Be(channelType);
    }
}
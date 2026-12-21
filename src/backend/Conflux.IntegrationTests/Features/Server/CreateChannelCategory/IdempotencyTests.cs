using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Controllers.Server;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conflux.IntegrationTests.Features.Server.CreateChannelCategory;

public sealed class IdempotencyTests : IntegrationTestsBase {
    protected override void ConfigureTestServices(IServiceCollection services) {
        base.ConfigureTestServices(services);
        
        services.AddTransient<IStartupFilter, TestResponseDropStartupFilter>();
    }

    [Test]
    public async Task CreateChannelCategory_MissingIdempotencyKey_ReturnsExpectedResponse() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        var serverDto = await CreateServer(client, "TestServer");
        
        // act
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channel-categories");
        request.Content = JsonContent.Create(
            new ChannelCategoryController.CreateChannelCategoryRequest("Category"), 
            options: DefaultSerializerOptions
        );
        
        using var response = await client.SendAsync(request);
        
        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.NoIdempotencyKeyHeader));
    }
    
    [Test]
    public async Task CreateChannelCategory_Idempotency_OnlyCreatesOnce() {
        // setup user and server
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        var serverDto = await CreateServer(client, "TestServer");

        string idempotencyKey = Guid.NewGuid().ToString();
        
        // act
        await new Func<Task>(async () => {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channel-categories");
            SetIdempotencyKey(request, idempotencyKey);
            request.Headers.Add(ResponseDropSimulatingMiddleware.HeaderName, "1");
            request.Content = JsonContent.Create(
                new ChannelCategoryController.CreateChannelCategoryRequest("Category"), 
                options: DefaultSerializerOptions
            );
            
            await client.SendAsync(request);
        }).Should().ThrowAsync<HttpRequestException>();

        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverDto.Id}/channel-categories");
            SetIdempotencyKey(request, idempotencyKey);
            request.Content = JsonContent.Create(
                new ChannelCategoryController.CreateChannelCategoryRequest("Category"), 
                options: DefaultSerializerOptions
            );
            
            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.Created);
        }
        
        // assert
        await using var dbContext = await CreateDbContext();

        var categories = await dbContext.ChannelCategories
            .Where(c => c.CommunityServerId == serverDto.Id)
            .Include(c => c.Channels)
            .ToListAsync();

        var singleCategory = categories.Should().ContainSingle().Which;
        singleCategory.Name.Should().Be("Category");
        singleCategory.Channels.Should().BeEmpty();
        singleCategory.CommunityServerId.Should().Be(serverDto.Id);
    }
}
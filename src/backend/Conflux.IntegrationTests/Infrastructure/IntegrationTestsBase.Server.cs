using Conflux.Application.Dto;
using Conflux.Application.Enums;
using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.WebApi;
using Conflux.WebApi.Controllers;
using Conflux.WebApi.Controllers.Server;

namespace Conflux.IntegrationTests.Infrastructure;

partial class IntegrationTestsBase {
    protected async Task<ServerIdentityDto> CreateServer(HttpClient creatorClient, string? serverName = null, UploadFile? avatar = null) {
        await SetAntiforgeryToken(creatorClient);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/communities");
        SetIdempotencyKey(request);
        
        using MultipartFormDataContent content = new();
        content.Add(new StringContent(serverName ?? GetIsolatedName("server")), nameof(ServerController.CreateServerRequest.Name));

        if (avatar is { } uploadingAvatar) {
            content.Add(new StreamContent(uploadingAvatar.Stream), nameof(ServerController.CreateServerRequest.Avatar), uploadingAvatar.FileName);
        }
        
        request.Content = content;
        
        using var response = await creatorClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerIdentityDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }

    protected static async Task<string> CreateServerInvitation(HttpClient client, Guid serverId, Optional<int?> maxUses = default, Optional<InvitationExpireAfter> expireAfter = default) {
        await SetAntiforgeryToken(client);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/invitations");
        SetIdempotencyKey(request);
        request.Content = JsonContent.Create(new InvitationController.CreateInvitationRequest(
            serverId,
            maxUses,
            expireAfter
        ), options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<string>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }

    protected static async Task JoinServer(HttpClient client, string invitationId) {
        await SetAntiforgeryToken(client);
        
        using var response = await client.PostAsync($"api/invitations/{invitationId}/join", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected static async Task<ServerRoleDto> CreateServerRole(HttpClient client, Guid serverId, string name) {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/communities/{serverId}/roles");
        request.Content = JsonContent.Create(new RoleController.CreateRoleRequest(name), options: DefaultSerializerOptions);
        SetIdempotencyKey(request);
            
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerRoleDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }

    protected static async Task<ServerRoleDto> UpdateServerRole(
        HttpClient client, 
        Guid serverId, 
        Guid roleId, 
        RoleController.UpdateRoleRequest request
    ) {
        using var response = await client.PatchAsJsonAsync(
            $"api/communities/{serverId}/roles/{roleId}", 
            request,
            DefaultSerializerOptions
        );
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerRoleDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }

    protected static async Task UpdateServerMemberRoles(
        HttpClient client, 
        Guid serverId, 
        Guid userId,
        IReadOnlyCollection<Guid>? addRoleIds = null,
        IReadOnlyCollection<Guid>? removeRoleIds = null
    ) {
        using var response = await client.PatchAsJsonAsync(
            $"api/communities/{serverId}/members/{userId}/roles",
            new ServerMemberController.UpdateMemberRolesRequest(addRoleIds, removeRoleIds), 
            DefaultSerializerOptions
        );
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected static async Task<ServerMemberAuthorizeInfoDto> GetServerMemberAuthorizeInfo(HttpClient client, Guid serverId) {
        var response = await client.GetFromJsonAsync<ApiResponse<ServerMemberAuthorizeInfoDto>>(
            $"api/communities/{serverId}/details/authorize",
            DefaultSerializerOptions
        );

        response.Should().NotBeNull();
        response.Error.Code.Should().BeNullOrEmpty();
        response.Data.Should().NotBeNull();

        return response.Data;
    }
    
    protected static async Task<ChannelCategoryIdentityDto> CreateChannelCategory(
        HttpClient client, 
        Guid serverId, 
        ChannelCategoryController.CreateChannelCategoryRequest request
    ) {
        await SetAntiforgeryToken(client);
        
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverId}/channel-categories");
        SetIdempotencyKey(httpRequest);
        httpRequest.Content = JsonContent.Create(request, options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(httpRequest);
        
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ChannelCategoryIdentityDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }

    protected static async Task<ServerChannelIdentityDto> CreateChannel(
        HttpClient client, 
        Guid serverId, 
        ChannelController.CreateChannelRequest request
    ) {
        await SetAntiforgeryToken(client);
        
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/communities/{serverId}/channels");
        SetIdempotencyKey(httpRequest);
        httpRequest.Content = JsonContent.Create(request, options: DefaultSerializerOptions);
        
        using var response = await client.SendAsync(httpRequest);
        
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerChannelIdentityDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        return apiResponse.Data;
    }
}
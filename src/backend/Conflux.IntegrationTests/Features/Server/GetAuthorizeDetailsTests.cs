using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Microsoft.EntityFrameworkCore;

namespace Conflux.IntegrationTests.Features.Server;

public sealed class GetAuthorizeDetailsTests : IntegrationTestsBase {
    [Test]
    public async Task GetAuthorizeDetails_NoServer_Returns400() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 0);
        
        using var response = await client.GetAsync($"api/communities/{Guid.Empty}/details/authorize");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("([Ss]erver|[Mm]ember)");
    }
    
    [Test]
    public async Task GetAuthorizeDetails_NotServerMember_Returns400() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        using var response = await clients[1].GetAsync($"api/communities/{serverDto.Id}/details/authorize");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().MatchRegex("[Mm]ember");
    }
    
    [Test]
    public async Task GetAuthorizeDetails_NewServerAndMember_ReturnsExpectedResponse() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);
        
        using var response = await clients[1].GetAsync($"api/communities/{serverDto.Id}/details/authorize");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerMemberAuthorizeInfoDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        var authorizeInfo = apiResponse.Data;
        authorizeInfo.AuthorizeLevel.Should().Be(-1);
        authorizeInfo.EffectivePermissions.Should().BeEmpty();
        authorizeInfo.IsBanned.Should().BeFalse();
    }

    [Test]
    public async Task GetAuthorizeDetails_DefaultRoleWithPermissionsNewMember_ReturnsExpectedResponse() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        await using var dbContext = await CreateDbContext();
        var defaultRoleId = await dbContext.CommunityServerRoles
            .Where(r => r.CommunityServerId == serverDto.Id && r.SpecialRoleType == SpecialRoleType.Default)
            .Select(r => r.Id)
            .SingleAsync();

        await UpdateServerRole(clients[0], serverDto.Id, defaultRoleId, new(
            Optional<string>.Undefined, 
            Optional<int>.Undefined, 
            new Dictionary<ServerPermission, PermissionState> {
                [ServerPermission.SendMessage] = PermissionState.Enable,
                [ServerPermission.EditMessage] = PermissionState.Enable,
                [ServerPermission.DeleteMessage] = PermissionState.Enable,
            }
        ));
        
        using var response = await clients[1].GetAsync($"api/communities/{serverDto.Id}/details/authorize");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<ServerMemberAuthorizeInfoDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        var authorizeInfo = apiResponse.Data;
        authorizeInfo.AuthorizeLevel.Should().Be(-1);
        authorizeInfo.EffectivePermissions.Should().BeEquivalentTo([ServerPermission.SendMessage, ServerPermission.EditMessage, ServerPermission.DeleteMessage]);
        authorizeInfo.IsBanned.Should().BeFalse();
    }
}
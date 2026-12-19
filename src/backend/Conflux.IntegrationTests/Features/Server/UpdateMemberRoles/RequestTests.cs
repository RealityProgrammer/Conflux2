using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;

namespace Conflux.IntegrationTests.Features.Server.UpdateMemberRoles;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task UpdateMemberRoles_MissingAddRoleIds_NotReturnsBadRequest() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var testUser1Id = GetUserId(1);

        using var response = await clients[0].PatchAsJsonAsync($"api/communities/{serverDto.Id}/members/{testUser1Id}/roles", new {
            removeRoleIds = Array.Empty<Guid>(),
        }, DefaultSerializerOptions);
        
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().NotBe(nameof(Errors.ValidationErrorsOccurred));
    }
    
    [Test]
    public async Task UpdateMemberRoles_MissingRemoveRoleIds_NotReturnsBadRequest() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        var invitationId = await CreateServerInvitation(clients[0], serverDto.Id);
        await JoinServer(clients[1], invitationId);

        var testUser1Id = GetUserId(1);

        using var response = await clients[0].PatchAsJsonAsync($"api/communities/{serverDto.Id}/members/{testUser1Id}/roles", new {
            addRoleIds = Array.Empty<Guid>(),
        }, DefaultSerializerOptions);
        
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().NotBe(nameof(Errors.ValidationErrorsOccurred));
    }
}
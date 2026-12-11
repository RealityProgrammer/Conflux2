using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using System.Collections.ObjectModel;

namespace Conflux.IntegrationTests.Features.Server.UpdateRole;

public sealed class RequestTests : IntegrationTestsBase {
    [Test]
    public async Task UpdateRole_MissingName_NotReturnsBadRequest() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Old");
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{role.Id}", 
            new {
                authorizeLevel = 10,
                permissionStates = ReadOnlyDictionary<ServerPermission, PermissionState>.Empty,
            },
            DefaultSerializerOptions
        );
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task UpdateRole_MissingAuthorizeLevel_NotReturnsBadRequest() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Old");
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{role.Id}", 
            new {
                name = "New",
                permissionStates = ReadOnlyDictionary<ServerPermission, PermissionState>.Empty,
            },
            DefaultSerializerOptions
        );
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }
    
    [Test]
    public async Task UpdateRole_MissingPermissionStates_NotReturnsBadRequest() {
        var clients = await QuickSetupUserClients(0, 1);
        var serverDto = await CreateServer(clients[0]);
        
        var role = await CreateServerRole(clients[0], serverDto.Id, "Old");
        
        using var response = await clients[0].PatchAsJsonAsync(
            $"api/communities/{serverDto.Id}/roles/{role.Id}", 
            new {
                name = "New",
                authorizeLevel = 10,
            },
            DefaultSerializerOptions
        );
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }
}
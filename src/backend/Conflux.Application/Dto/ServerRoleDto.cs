using Conflux.Domain.Enums;

namespace Conflux.Application.Dto;

public sealed record ServerRoleDto(
    Guid Id,
    string Name,
    IReadOnlyDictionary<ServerPermission, PermissionState> Permissions,
    int AuthorizeLevel
);
using Conflux.Domain.Enums;
using MemoryPack;

namespace Conflux.Application.Dto;

[MemoryPackable]
public sealed partial record ServerRoleAuthorizeDto(
    SpecialRoleType SpecialRoleType,
    int AuthorizeLevel, 
    IReadOnlyDictionary<ServerPermission, PermissionState> Permissions
);
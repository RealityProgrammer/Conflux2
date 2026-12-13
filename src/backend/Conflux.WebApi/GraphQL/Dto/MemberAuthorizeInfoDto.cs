using Conflux.Domain.Enums;
using System.Collections.Frozen;

namespace Conflux.WebApi.GraphQL.Dto;

public sealed class MemberAuthorizeInfoDto {
    public int AuthorizeLevel { get; set; }
    public bool IsBanned { get; set; }
    public IReadOnlySet<ServerPermission> Permissions { get; set; } = FrozenSet<ServerPermission>.Empty;
}
using Conflux.Application.Notifications;
using Conflux.Domain.Dto;
using Conflux.WebApi.GraphQL.Dto;
using Conflux.WebApi.Notifications.Users;
using Mapster;

namespace Conflux.WebApi;

public sealed class MappingConfiguration : IRegister {
    public void Register(TypeAdapterConfig config) {
        config.NewConfig<ServerMemberAuthorizeInfoDto, MemberAuthorizeInfoDto>()
            .Map(d => d.Permissions, s => s.EffectivePermissions);

        config.NewConfig<UserPresenceChangedNotification, UserPresenceChangedEvent>()
            .Map(d => d.Status, s => s.NewStatus);
    }
}
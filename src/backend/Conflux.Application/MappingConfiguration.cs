using Conflux.Application.Dto;
using Conflux.Domain.Entities;
using Mapster;

namespace Conflux.Application;

[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
public sealed class MappingConfiguration : IRegister {
    public void Register(TypeAdapterConfig config) {
        config.NewConfig<Emoji, EmojiDto>();
        
        config.NewConfig<CommunityServer, ServerIdentityDto>();
    }
}
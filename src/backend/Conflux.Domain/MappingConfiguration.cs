using Conflux.Domain.Dto;
using Conflux.Domain.Entities;
using Mapster;
using System.Diagnostics.CodeAnalysis;

namespace Conflux.Domain;

[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
internal sealed class MappingConfiguration : IRegister {
    public void Register(TypeAdapterConfig config) {
        config.NewConfig<ChannelCategory, ChannelCategoryIdentityDto>();
        
        config.NewConfig<ChannelCategory, ChannelCategoryDetailDto>();
        
        config.NewConfig<FriendRequest, FriendRequestSummary>();

        config.NewConfig<MediaItem, MediaItemDto>();
        config.NewConfig<MediaItem, MessageAttachmentDto>();

        config.NewConfig<Message, MessageSearchDto>();
        config.NewConfig<Message, PinnedMessageDto>()
            .Map(d => d.AttachmentsCount, s => s.Attachments.Count);

        config.NewConfig<ApplicationUser, PinnedMessageSender>();
        config.NewConfig<ApplicationUser, UserIdentityProfileDto>();

        config.NewConfig<Channel, ServerChannelIdentityDto>()
            .Map(d => d.ChannelType, s => s.Type)
            .Map(d => d.CategoryId, s => s.ChannelCategoryId);
    }
}
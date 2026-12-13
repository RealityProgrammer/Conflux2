using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class ChannelCategoryDetailDto {
    [Required] public Guid? Id { get; set; }
    [Required] public string? Name { get; set; }
    [Required] public ICollection<ServerChannelIdentityDto> Channels { get; set; } = [];
}
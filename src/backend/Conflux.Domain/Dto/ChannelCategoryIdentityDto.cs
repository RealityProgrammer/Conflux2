using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class ChannelCategoryIdentityDto {
    [Required] public Guid Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
}
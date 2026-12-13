using Conflux.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class ServerChannelIdentityDto {
    [Required] public Guid Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    [Required] public ChannelType ChannelType { get; set; }
    [Required] public Guid? CategoryId { get; set; }
}
using Conflux.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class ServerChannelIdentityDto {
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ChannelType ChannelType { get; set; }
    public Guid? CategoryId { get; set; }
}
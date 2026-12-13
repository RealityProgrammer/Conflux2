using System.ComponentModel.DataAnnotations;

namespace Conflux.Application.Dto;

public sealed class ServerIdentityDto {
    [Required] public Guid Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    [Required] public int? AvatarVersion { get; set; }
}
using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class UserIdentityProfileDto {
    [Required] public Guid Id { get; set; }
    [Required] public string? UserName { get; set; }
    [Required] public string? DisplayName { get; set; }
    [Required] public int? AvatarVersion { get; set; }
}
using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class MediaItemDto {
    [Required] public short Version { get; set; }
    [Required] public short Order { get; set; }
    [Required] public string ContentType { get; set; } = string.Empty;
}
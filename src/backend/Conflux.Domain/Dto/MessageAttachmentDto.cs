using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class MessageAttachmentDto {
    [Required] public Guid Id { get; set; }
    [Required] public string FileName { get; set; } = string.Empty;
    [Required] public string ContentType { get; set; } = string.Empty;
}
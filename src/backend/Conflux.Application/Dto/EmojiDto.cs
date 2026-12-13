using System.ComponentModel.DataAnnotations;

namespace Conflux.Application.Dto;

public sealed class EmojiDto {
    [Required] public Guid Id { get; set; }
    [Required] public string ShortCode { get; set; } = string.Empty;
    [Required] public Guid ServerId { get; set; }
    [Required] public Guid CreatorId { get; set; }
    [Required] public DateTimeOffset CreatedAt { get; set; }
}
using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class PinnedMessageSender {
    [Required] public Guid Id { get; set; }
    [Required] public string? DisplayName { get; set; }
    [Required] public int? AvatarVersion { get; set; }
}

public sealed class PinnedMessageDto {
    [Required] public Guid Id { get; set; }
    [Required] public string? Body { get; set; }
    [Required] public PinnedMessageSender? Sender { get; set; }
    [Required] public DateTimeOffset CreatedAt { get; set; }
    [Required] public DateTimeOffset? PinnedAt { get; set; }
    [Required] public int AttachmentsCount { get; set; }
}

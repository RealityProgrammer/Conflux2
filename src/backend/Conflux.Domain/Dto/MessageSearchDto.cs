using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class MessageSearchDto {
	[Required] public Guid Id { get; set; }
	[Required] public string? Body { get; set; }
	[Required] public UserIdentityProfileDto Sender { get; set; } = null!;
	[Required] public DateTimeOffset CreatedAt { get; set; }
	[Required] public IList<MessageAttachmentDto> Attachments { get; set; } = [];
}

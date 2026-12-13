using Conflux.Domain;
using Conflux.Domain.Dto;

namespace Conflux.Application.Dto;

public sealed record EditedMessageDto(
    Optional<string?> Body, 
    Optional<IReadOnlyList<MessageAttachmentDto>> Attachments
);
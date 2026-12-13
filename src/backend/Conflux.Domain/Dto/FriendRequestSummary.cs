using Conflux.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace Conflux.Domain.Dto;

public sealed class FriendRequestSummary {
    [Required] public Guid Id { get; set; }
    [Required] public FriendRequestStatus Status { get; set; }
    [Required] public UserIdentityProfileDto Sender { get; set; } = null!;
    [Required] public UserIdentityProfileDto Receiver { get; set; } = null!;
}
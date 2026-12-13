using Conflux.WebApi.Notifications.Calling;
using Conflux.WebApi.Notifications.Friend;
using Conflux.WebApi.Notifications.Conversation;
using Conflux.WebApi.Notifications.Server;
using Conflux.WebApi.Notifications.Users;

namespace Conflux.WebApi.SignalR;

public interface IConfluxClient {
    Task Connected(CancellationToken cancellationToken = default);
    
    Task FriendRequestReceived(FriendRequestReceivedEvent data, CancellationToken cancellationToken = default);
    Task FriendRequestCanceled(FriendRequestCanceledEvent data, CancellationToken cancellationToken = default);
    Task FriendRequestAccepted(FriendRequestAcceptedEvent data, CancellationToken cancellationToken = default);
    Task FriendRequestRejected(FriendRequestRejectedEvent data, CancellationToken cancellationToken = default);
    Task Unfriended(UnfriendedEvent data, CancellationToken cancellationToken = default);

    Task MessageReceived(MessageReceivedEvent data, CancellationToken cancellationToken = default);
    Task MessageEdited(MessageEditedEvent data, CancellationToken cancellationToken = default);
    Task MessageDeleted(MessageDeletedEvent data, CancellationToken cancellationToken = default);
    Task MessagePinned(MessagePinnedEvent data, CancellationToken cancellationToken = default);
    Task MessageUnpinned(MessageUnpinnedEvent data, CancellationToken cancellationToken = default);
    Task MessageMentionReceived(MessageMentionReceivedEvent data, CancellationToken cancellationToken = default);

    Task DirectConversationUpdated(DirectConversationUpdatedEvent data, CancellationToken cancellationToken = default);

    Task ServerRoleCreated(ServerRoleCreatedEvent data, CancellationToken cancellationToken = default);
    Task ServerDefaultRoleUpdated(ServerDefaultRoleUpdatedEvent data, CancellationToken cancellationToken = default);
    Task ServerRoleUpdated(ServerRoleUpdatedEvent data, CancellationToken cancellationToken = default);
    Task ServerRoleDeleted(ServerRoleDeletedEvent data, CancellationToken cancellationToken = default);

    Task ServerChannelCategoryCreated(ServerChannelCategoryCreatedEvent data, CancellationToken cancellationToken = default);
    Task ServerChannelCategoryDeleted(ServerChannelCategoryDeletedEvent data, CancellationToken cancellationToken = default);

    Task ServerChannelCreated(ServerChannelCreatedEvent data, CancellationToken cancellationToken = default);
    Task ServerChannelDeleted(ServerChannelDeletedEvent data, CancellationToken cancellationToken = default);

    Task MemberRolesUpdated(MemberRolesUpdatedEvent data, CancellationToken cancellationToken = default);

    Task KickedFromServer(KickedFromServerEvent data, CancellationToken cancellationToken = default);
    Task BannedFromServer(Guid serverId, CancellationToken cancellationToken = default);
    Task UnbannedFromServer(Guid serverId, CancellationToken cancellationToken = default);

    Task JoinedServer(JoinedServerEvent data, CancellationToken cancellationToken = default);
    Task LeftServer(LeftServerEvent data, CancellationToken cancellationToken = default);
    Task UserJoinedServer(UserJoinedServerEvent data, CancellationToken cancellationToken = default);
    Task UserLeftServer(UserLeftServerEvent data, CancellationToken cancellationToken = default);
    Task ServerMemberKicked(ServerMemberKickedEvent data, CancellationToken cancellationToken = default);
    Task ServerMemberWarned(ServerMemberWarnedEvent data, CancellationToken cancellationToken = default);
    Task ServerMemberBanned(ServerMemberBannedEvent data, CancellationToken cancellationToken = default);
    Task ServerMemberUnbanned(ServerMemberUnbannedEvent data, CancellationToken cancellationToken = default);
    Task CreatedServer(CreatedServerEvent data, CancellationToken cancellationToken = default);
    Task EmojiCreated(EmojiCreatedEvent data, CancellationToken cancellationToken = default);
    Task EmojiDeleted(EmojiDeletedEvent data, CancellationToken cancellationToken = default);

    Task UpdateModerationLog(CancellationToken cancellationToken = default);

    Task UserTyping(UserTypingEvent data, CancellationToken cancellationToken = default);
    Task PresenceUpdated(UserPresenceChangedEvent data, CancellationToken cancellationToken = default);

    Task IncomingDirectCall(IncomingCallEvent data, CancellationToken cancellationToken = default);
    Task DirectCallCanceled(DirectCallCanceledEvent data, CancellationToken cancellationToken = default);
    Task DirectCallDenied(DirectCallDeniedEvent data, CancellationToken cancellationToken = default);
    Task DirectCallAccepted(DirectCallAcceptedEvent data, CancellationToken cancellationToken = default);
    Task DirectCallEnded(DirectCallEndedEvent data, CancellationToken cancellationToken = default);
    Task DirectCallDropped(DirectCallDroppedEvent data, CancellationToken cancellationToken = default);

    Task ReceiveCallOffer(string userIdentifier, string sdp);
    Task ReceiveCallAnswer(string userIdentifier, string sdp);
    Task ReceiveIceCandidate(string userIdentifier, string sdp);

    Task ReactionsCountsSynchronized(ReactionsCountsSynchronizedEvent data, CancellationToken cancellationToken = default);
    Task ReactionsActionsSynchronized(ReactionsActionsSynchronizedEvent data, CancellationToken cancellationToken = default);
}

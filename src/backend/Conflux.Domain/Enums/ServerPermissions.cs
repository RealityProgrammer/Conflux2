namespace Conflux.Domain.Enums;

public enum ServerPermission {
    ManageRoles,
    CreateRole,
    UpdateRole,
    DeleteRole,
    
    CreateChannel,
    DeleteChannel,
    
    UpdateMemberRoles,
    ManageMembers,
    KickMembers,
    WarnMembers,
    BanMembers,
    UnbanMembers,
    
    ReadModerationLogs,
    CreateInvitation,
    
    ReadMessage,
    SendMessage,
    EditMessage,
    DeleteMessage,
    PinMessage,
    UnpinMessage,
    
    ManageEmojis,
    CreateEmoji,
    DeleteEmoji,
}
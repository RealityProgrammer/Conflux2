using System.Text;

namespace Conflux.Domain;

public static class Errors {
    public static Error InvalidCredentials() => 
        new(nameof(InvalidCredentials), "Invalid credentials.");
    
    public static Error InvalidCredentials(string serviceName) => 
        new(nameof(InvalidCredentials), $"Invalid {serviceName} credentials.");

    public static Error NoUserFoundFromEmail() => 
        new(nameof(NoUserFoundFromEmail), "No user found from the provided email address.");
    
    public static Error EmailAttachedToAccount() => 
        new(nameof(EmailAttachedToAccount), "Email attached to an existing account.");
    
    public static Error NoUserFoundFromId() => 
        new(nameof(NoUserFoundFromId), "User not found.");
    
    public static Error NoUserFoundFromId(Guid id) => 
        new(nameof(NoUserFoundFromId), $"User (Id = {id}) not found.");

    public static Error InvalidRefreshToken() =>
        new(nameof(InvalidRefreshToken), "Invalid refresh token.");
    
    public static Error ExpiredRefreshToken() =>
        new(nameof(ExpiredRefreshToken), "Expired refresh token.");

    public static Error UserAlreadyVerified() =>
        new(nameof(UserAlreadyVerified), "User is already verified.");
    
    public static Error UnexpectedError() =>
        new(nameof(UnexpectedError), "Unexpected error happened.");
    
    public static Error InvalidConfirmationCode() =>
        new(nameof(InvalidConfirmationCode), "Invalid confirmation code.");

    public static Error AntiforgeryTokenVerificationFailed() =>
        new(nameof(AntiforgeryTokenVerificationFailed), "Anti-forgery token verification failed.");

    public static Error ValidationErrorsOccurred(Dictionary<string, string[]> fieldErrors) =>
        new(nameof(ValidationErrorsOccurred), "One or more validation errors occurred.", fieldErrors);
    
    public static Error MissingConfiguration(string name) =>
        new(nameof(MissingConfiguration), $"Missing {name} configuration.");
    
    public static Error ConnectionFailure(string toWhere) =>
        new(nameof(ConnectionFailure), $"Failed to establish connection to {toWhere}.");
    
    public static Error OperationFailure(string doWhat) =>
        new(nameof(OperationFailure), $"Failed to {doWhat}.");
    
    public static Error OperationFailure(string doWhat, string? because) =>
        new(nameof(OperationFailure), $"Failed to {doWhat}{(string.IsNullOrEmpty(because) ? '.' : $" because {because}.")}");

    public static Error Discontinued(string description) => new(nameof(Discontinued), description);

    public static Error ResourceNotFound() =>
        new(nameof(ResourceNotFound), $"Resource not found.");
    
    public static Error ResourceNotFound(string typeOfResource) =>
        new(nameof(ResourceNotFound), $"{typeOfResource} not found.");

    public static Error ResourceNotFound(string typeOfResource, IReadOnlyCollection<KeyValuePair<string, string>> properties) {
        if (properties.Count == 0) {
            return new(nameof(ResourceNotFound), $"{typeOfResource} not found.");
        }

        var sb = new StringBuilder().Append(typeOfResource).Append(" (");

        foreach ((var key, var value) in properties) {
            sb.Append(key).Append(" = ").Append(value).Append(", ");
        }

        sb.Length -= 2;
        string message =  sb.Append(") not found.").ToString();
        
        return new(nameof(ResourceNotFound), message);
    }
    
    public static Error ResourceExpired(string typeOfResource) =>
        new(nameof(ResourceExpired), $"{typeOfResource} expired.");
    
    public static Error ResourceMaxUsed(string typeOfResource) =>
        new(nameof(ResourceMaxUsed), $"{typeOfResource} exceeding the usage limit.");

    public static Error MissingArgument(string argumentName) =>
        new(nameof(MissingArgument), $"{argumentName} is missing.");

    public static Error InvalidIdentifier() =>
        new(nameof(InvalidIdentifier), "Invalid identifier.");

    public static Error WaitingForAcceptance() =>
        new(nameof(WaitingForAcceptance), "Receiver is waiting for acceptance on their side.");
    
    public static Error AlreadyFriended() =>
        new(nameof(WaitingForAcceptance), "Already friended.");
    
    public static Error FriendRequestCanceled() =>
        new(nameof(FriendRequestCanceled), "Friend request has been canceled.");
    
    public static Error FriendRequestRejected() =>
        new(nameof(FriendRequestRejected), "Friend request has been rejected.");
    
    public static Error Unauthorized(string description) =>
        new(nameof(Unauthorized), description);
    
    public static Error DisallowSelfAction(string description) =>
        new(nameof(DisallowSelfAction), description);

    public static Error NotFriend() =>
        new(nameof(NotFriend), "Users are not friend.");
    
    public static Error NoFriendRequest() =>
        new(nameof(NoAcceptedFriendRequest), "No friend request between 2 users.");

    public static Error NoAcceptedFriendRequest() =>
        new(nameof(NoAcceptedFriendRequest), "No accepted friend request between 2 users.");

    public static Error AttachmentUploadFailure() =>
        new(nameof(AttachmentUploadFailure), "Failed to upload attachments.");
    
    public static Error EmptyMessageContent() =>
        new(nameof(EmptyMessageContent), "Empty message content.");
    
    public static Error Forbidden(string message) =>
        new(nameof(Forbidden), message);

    public static Error NoIdempotencyKeyHeader() =>
        new(nameof(NoIdempotencyKeyHeader), "Missing Idempotency-Key header.");

    public static Error AlreadyJoinedServer() =>
        new(nameof(AlreadyJoinedServer), "User is already joined server.");

    public static Error ResourceNoLongerValid(string typeOfResource) =>
        new(nameof(ResourceNoLongerValid), $"{typeOfResource} is no longer valid.");
    
    public static Error TooManyRequests() =>
        new(nameof(TooManyRequests), "Too many requests.");
    
    public static Error ServerMemberNotActive() =>
        new(nameof(ServerMemberNotActive), "Community server member is not active.");
    
    public static Error FileNotExists(string file) =>
        new(nameof(FileNotExists), $"File {file} does not exist.");
    
    public static Error AlreadyInCall() =>
        new(nameof(AlreadyInCall), "Caller is already in call.");
    
    public static Error CalleeBusy() =>
        new(nameof(CalleeBusy), "User is busy.");

    public static Error InvalidCallStates() =>
        new(nameof(InvalidCallStates), "Invalid call states.");
    
    public static Error FileBackupFailure() =>
        new(nameof(FileBackupFailure), "File backup failed.");

    public static Error MediaUploadError() =>
        new(nameof(MediaUploadError), "Media upload failed.");
    
    public static Error PendingAccountDeletionExists() =>
        new(nameof(PendingAccountDeletionExists), "Account delete request already exists.");
    
    public static Error NoPendingAccountDeletion() =>
        new(nameof(NoPendingAccountDeletion), "No pending account deletion.");

    public static Error RequireNonDeletingAccount() =>
        new(nameof(RequireNonDeletingAccount), "Account must not be deleting.");
    
    public static Error StorageError(string message, string? details = null) =>
        new(nameof(StorageError), message, details);
    
    public static Error AccountExpired() =>
        new(nameof(AccountExpired), "Account expired.");
    
    public static Error InvalidSession() => 
        new(nameof(InvalidSession), "Invalid session.");
    
    public static Error SessionNotFound(Guid sessionId) => 
        new(nameof(SessionNotFound), $"Session {sessionId} was not found.");
    
    public static Error ServerEmojiLimit() =>
        new(nameof(ServerEmojiLimit), "Server has hit emoji limit.");

    public static Error MessageUniqueReactionLimit(int count) =>
        new(nameof(MessageUniqueReactionLimit), $"Message has hit unique reaction limit ({count}).");
}
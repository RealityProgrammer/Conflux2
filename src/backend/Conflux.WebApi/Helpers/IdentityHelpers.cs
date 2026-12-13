namespace Conflux.WebApi.Helpers;

internal static class IdentityHelpers {
    public static bool TryExtractRefreshToken(
        IRequestCookieCollection cookieCollection, 
        out Guid userId, 
        out Guid sessionId, 
        out string refreshToken
    ) {
        if (!cookieCollection.TryGetValue("X-Refresh-Token", out var cookiePayload)) {
            goto failure;
        }

        string decodedPayload;

        try {
            decodedPayload = Encoding.UTF8.GetString(Convert.FromBase64String(cookiePayload));
        } catch {
            goto failure;
        }

        if (
            decodedPayload.Split(':', 3) is not { Length: 3 } parts ||
            !Guid.TryParse(parts[0], out userId) ||
            !Guid.TryParse(parts[1], out sessionId)
        ) {
            goto failure;
        }

        refreshToken = parts[2];
        return true;

        failure:
        userId = sessionId = Guid.Empty;
        refreshToken = string.Empty;
        return false;
    }
}
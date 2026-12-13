using Conflux.Application.Dto;
using Conflux.Application.Services;
using Conflux.Domain;

namespace Conflux.Application.Features.Identity;

public sealed record QuerySessionsResult(SessionDetails CurrentSession, List<SessionDetails> AllSessions);

public sealed record QuerySessions : IQuery<Result<QuerySessionsResult>>;

public sealed class QuerySessionsHandler(
    ICurrentUserService currentUserService,
    ISessionService sessionService
) : IQueryHandler<QuerySessions, Result<QuerySessionsResult>> {
    public async ValueTask<Result<QuerySessionsResult>> Handle(
        QuerySessions query,
        CancellationToken cancellationToken
    ) {
        if (currentUserService.UserId is not { } userId) {
            return Errors.InvalidIdentifier();
        }

        if (currentUserService.SessionId is not { } sessionId) {
            return Errors.InvalidSession();
        }

        var currentSession = await sessionService.GetSession(userId, sessionId);

        if (currentSession == null) {
            return Errors.InvalidSession();
        }

        var allSessions = await sessionService.GetSessions(userId);

        return Result<QuerySessionsResult>.Success(new(currentSession, allSessions));
    }
}

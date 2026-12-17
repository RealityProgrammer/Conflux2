using Conflux.WebApi.Workers;
using Hangfire;

namespace Conflux.WebApi.Helpers;

internal static class ApplicationSetupHelpers {
    public static void AddRecurringJobs(WebApplication app) {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
        
        recurringJobManager.AddOrUpdate<DailyPurgeJob>(
            "prune-deleted-user-accounts",
            "default",
            job => job.Run(CancellationToken.None),
            Cron.Daily(),   // run job daily at 00:00 UTC
            new() {
                TimeZone = TimeZoneInfo.Utc,
            }
        );
    }
}
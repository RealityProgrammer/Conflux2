using Conflux.Application.Services;

namespace Conflux.WebApi.Workers;

internal sealed class CallCleanupWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<CallCleanupWorker> logger
) : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        try {
            using var scope = scopeFactory.CreateScope();
            
            var callingService = scope.ServiceProvider.GetRequiredService<ICallingService>();
            await callingService.CleanCallStates();
        } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
            // Host is shutting down
        } catch (Exception ex) {
            logger.LogError(ex, "Failed to clean stale call states on startup.");
        }
    }
}
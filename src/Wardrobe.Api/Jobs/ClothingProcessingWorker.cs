using Wardrobe.Application.Security;
using Wardrobe.Infrastructure.Jobs;

namespace Wardrobe.Api.Jobs;

public sealed class ClothingProcessingWorker(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<ClothingProcessingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextCleanup = DateTimeOffset.MinValue;
        var nextWarning = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = false;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var jobs = scope.ServiceProvider.GetRequiredService<ClothingJobRunner>();
                processed = await jobs.RunOneAsync(stoppingToken);
                if (timeProvider.GetUtcNow() >= nextCleanup)
                {
                    await jobs.CleanupAsync(stoppingToken);
                    nextCleanup = timeProvider.GetUtcNow().AddMinutes(10);
                }
            }
            catch (OwnerSetupRequiredException) { }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                if (timeProvider.GetUtcNow() >= nextWarning)
                {
                    logger.LogWarning("Local processing worker is unavailable. ErrorType={ErrorType}. No personal payload is logged.",
                        exception.GetType().Name);
                    nextWarning = timeProvider.GetUtcNow().AddMinutes(1);
                }
            }
            if (!processed)
            {
                try { await Task.Delay(TimeSpan.FromSeconds(2), timeProvider, stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            }
        }
    }
}

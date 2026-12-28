using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Images;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Images;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Recognition;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Infrastructure.Jobs;

public sealed class ClothingJobRunner(
    WardrobeDbContext schedulerDatabase, DbContextOptions<WardrobeDbContext> databaseOptions,
    PrivateDataDirectory directory, PrivateAssetStore assets, IImageProcessor processor,
    IBackgroundRemovalProcessor backgroundRemoval, ClothingTaggingExecutor tagging,
    WardrobeMediaOptions options, TimeProvider timeProvider)
{
    public async Task<bool> RunOneAsync(CancellationToken stoppingToken)
    {
        directory.RequireDatabase();
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await schedulerDatabase.ProcessingJobs.IgnoreQueryFilters()
            .Where(row => row.Status == ProcessingStatus.Running && row.LeaseUntilUtc <= now && row.AttemptCount >= row.MaxAttempts)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Status, ProcessingStatus.Failed)
                .SetProperty(row => row.ErrorCode, "job_attempts_exhausted")
                .SetProperty(row => row.SafeErrorMessage, "Processing stopped after its bounded retry limit.")
                .SetProperty(row => row.CompletedUtc, (DateTime?)now).SetProperty(row => row.UpdatedUtc, now)
                .SetProperty(row => row.LeaseToken, (Guid?)null).SetProperty(row => row.LeaseUntilUtc, (DateTime?)null), stoppingToken);

        var candidate = await schedulerDatabase.ProcessingJobs.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.AttemptCount < row.MaxAttempts &&
                ((row.Status == ProcessingStatus.Pending && row.NextAttemptUtc <= now) ||
                 (row.Status == ProcessingStatus.Running && row.LeaseUntilUtc <= now)))
            .OrderBy(row => row.NextAttemptUtc).ThenBy(row => row.Id)
            .Select(row => new { row.Id, row.OwnerId }).FirstOrDefaultAsync(stoppingToken);
        if (candidate is null) return false;
        var token = Guid.NewGuid();
        var claimed = await schedulerDatabase.ProcessingJobs.IgnoreQueryFilters()
            .Where(row => row.Id == candidate.Id && row.AttemptCount < row.MaxAttempts &&
                ((row.Status == ProcessingStatus.Pending && row.NextAttemptUtc <= now) ||
                 (row.Status == ProcessingStatus.Running && row.LeaseUntilUtc <= now)))
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Status, ProcessingStatus.Running)
                .SetProperty(row => row.AttemptCount, row => row.AttemptCount + 1)
                .SetProperty(row => row.LeaseToken, (Guid?)token)
                .SetProperty(row => row.LeaseUntilUtc, (DateTime?)now.AddSeconds(options.JobLeaseSeconds))
                .SetProperty(row => row.UpdatedUtc, now), stoppingToken);
        if (claimed != 1) return true;

        await using var database = new WardrobeDbContext(databaseOptions, new FixedOwner(candidate.OwnerId), timeProvider);
        var job = await database.ProcessingJobs.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == candidate.Id && row.LeaseToken == token, stoppingToken);
        if (job is null) return true;
        PreparedImage? result = null;
        var linked = false;
        string? previousKey = null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.JobTimeoutSeconds));
            if (job.Operation == ProcessingOperation.Tagging)
            {
                await tagging.ExecuteAsync(job, token, timeout.Token);
                return true;
            }
            var original = await database.ClothingImages.AsNoTracking()
                .SingleOrDefaultAsync(row => row.ItemId == job.ItemId && row.Kind == ImageKind.Original, stoppingToken)
                ?? throw new WardrobeRequestException(404, "original_image_missing", "The original image is unavailable.");
            result = job.Operation == ProcessingOperation.Thumbnail
                ? await processor.CreateThumbnailAsync(original.StorageKey, timeout.Token)
                : await backgroundRemoval.ProcessAsync(original.StorageKey, timeout.Token);
            (linked, previousKey) = await CompleteAsync(database, job, token, result, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Preserve the running lease; restart recovers it after expiry.
        }
        catch (OperationCanceledException)
        {
            await FailAsync(job, token, "job_timeout", "Processing timed out.", true);
        }
        catch (VisionProviderException exception)
        {
            await FailAsync(job, token, exception.Code, exception.Message, exception.Retryable, exception.RetryAfter);
        }
        catch (WardrobeRequestException exception)
        {
            var transient = (exception.StatusCode is 503 or 504) &&
                exception.Code != "image_processor_unavailable" &&
                exception.Code != LocalBackgroundRemovalOptions.ConfigurationRequiredCode &&
                !exception.Code.Contains("background_removal_unavailable", StringComparison.Ordinal);
            await FailAsync(job, token, exception.Code, exception.Message, transient);
        }
        catch (FileNotFoundException)
        {
            await FailAsync(job, token, "original_image_missing", "The original image is unavailable.", false);
        }
        catch (DirectoryNotFoundException)
        {
            await FailAsync(job, token, "original_image_missing", "The original image is unavailable.", false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await FailAsync(job, token, "image_storage_unavailable", "Private image storage is temporarily unavailable.", true);
        }
        catch (Exception)
        {
            await FailAsync(job, token, "image_processing_failed", "Image processing could not be completed.", false);
        }
        finally
        {
            if (result is not null && !linked)
                await assets.DeleteIfUnreferencedAsync(result.StorageKey, databaseOptions, timeProvider);
        }
        if (linked && previousKey is not null)
            await assets.DeleteIfUnreferencedAsync(previousKey, databaseOptions, timeProvider);
        return true;
    }

    private async Task<(bool Linked, string? PreviousKey)> CompleteAsync(WardrobeDbContext database, ProcessingJob claimedJob,
        Guid token, PreparedImage result, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var fenced = await database.ProcessingJobs.Where(row => row.Id == claimedJob.Id &&
                row.Status == ProcessingStatus.Running && row.LeaseToken == token)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UpdatedUtc, now), cancellationToken);
        if (fenced != 1) return (false, null);
        var job = await database.ProcessingJobs.SingleAsync(row => row.Id == claimedJob.Id, cancellationToken);
        var kind = job.Operation == ProcessingOperation.Thumbnail ? ImageKind.Thumbnail : ImageKind.Processed;
        var image = await database.ClothingImages.SingleOrDefaultAsync(row => row.ItemId == job.ItemId && row.Kind == kind, cancellationToken);
        var previousKey = image?.StorageKey;
        if (image is null)
        {
            image = new ClothingImage
            {
                OwnerId = job.OwnerId, ItemId = job.ItemId, Kind = kind, StorageKey = result.StorageKey,
                MimeType = "image/png", Sha256 = result.Sha256
            };
            database.ClothingImages.Add(image);
        }
        image.StorageKey = result.StorageKey;
        image.MimeType = "image/png";
        image.Width = result.Width;
        image.Height = result.Height;
        image.ByteCount = result.ByteCount;
        image.Sha256 = result.Sha256;
        job.Status = ProcessingStatus.Succeeded;
        job.CompletedUtc = now;
        job.ErrorCode = null;
        job.SafeErrorMessage = null;
        job.LeaseUntilUtc = null;
        job.LeaseToken = null;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (true, previousKey);
    }

    private async Task FailAsync(ProcessingJob job, Guid token, string code, string message, bool transient, TimeSpan? retryAfter = null)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var retry = transient && job.AttemptCount < job.MaxAttempts;
        var delay = TimeSpan.FromSeconds(Math.Min(60, 5 * Math.Pow(2, job.AttemptCount)));
        if (retryAfter is TimeSpan requestedDelay && requestedDelay > delay) delay = requestedDelay;
        await using var database = new WardrobeDbContext(databaseOptions, new FixedOwner(job.OwnerId), timeProvider);
        await database.ProcessingJobs.Where(row => row.Id == job.Id && row.LeaseToken == token && row.Status == ProcessingStatus.Running)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Status, retry ? ProcessingStatus.Pending : ProcessingStatus.Failed)
                .SetProperty(row => row.NextAttemptUtc, now.Add(delay))
                .SetProperty(row => row.ErrorCode, code).SetProperty(row => row.SafeErrorMessage, message)
                .SetProperty(row => row.CompletedUtc, retry ? null : (DateTime?)now)
                .SetProperty(row => row.UpdatedUtc, now).SetProperty(row => row.LeaseToken, (Guid?)null)
                .SetProperty(row => row.LeaseUntilUtc, (DateTime?)null));
    }

    public async Task CleanupAsync(CancellationToken cancellationToken)
    {
        directory.RequireDatabase();
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await schedulerDatabase.UploadAttempts.IgnoreQueryFilters().Where(row => row.ExpiresUtc <= now)
            .ExecuteDeleteAsync(cancellationToken);
        await schedulerDatabase.ProviderCalls.IgnoreQueryFilters().Where(row => row.CreatedUtc < now.AddDays(-30))
            .ExecuteDeleteAsync(cancellationToken);
        foreach (var path in assets.StaleStagePaths(now.AddHours(-options.StagingGraceHours)).Take(100).ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            assets.DeleteStage(path);
        }
        foreach (var key in assets.StaleObjectKeys(now.AddHours(-options.OrphanGraceHours)).Take(100).ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await assets.DeleteIfUnreferencedAsync(key, databaseOptions, timeProvider);
        }
    }
}

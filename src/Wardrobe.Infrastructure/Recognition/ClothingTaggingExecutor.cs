using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wardrobe.Application.Images;
using Wardrobe.Application.Recognition;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Images;
using Wardrobe.Infrastructure.Persistence;

namespace Wardrobe.Infrastructure.Recognition;

public sealed class ClothingTaggingExecutor(
    DbContextOptions<WardrobeDbContext> databaseOptions, IClothingVisionProvider provider,
    IImageProcessor images, PrivateAssetStore assets, VisionOptions options,
    TimeProvider timeProvider, ILogger<ClothingTaggingExecutor> logger)
{
    public async Task ExecuteAsync(ProcessingJob claimedJob, Guid token, CancellationToken cancellationToken)
    {
        var status = provider.Status;
        if (!status.IsAvailable) throw new VisionProviderException(status.UnavailableCode!, status.SafeMessage!);
        await using var database = new WardrobeDbContext(databaseOptions, new FixedOwner(claimedJob.OwnerId), timeProvider);
        var item = await database.ClothingItems.AsNoTracking().SingleAsync(row => row.Id == claimedJob.ItemId, cancellationToken);
        if (item.ArchivedUtc is not null)
            throw new VisionProviderException("vision_item_archived", "Restore the garment before requesting recognition.");
        var baseVersion = item.Version;
        var original = await database.ClothingImages.AsNoTracking()
            .SingleOrDefaultAsync(row => row.ItemId == item.Id && row.Kind == ImageKind.Original, cancellationToken)
            ?? throw new VisionProviderException("vision_original_missing", "The original image is unavailable. Enter metadata manually.");
        var input = status.SendsPhotos
            ? await ImageInputAsync(original.StorageKey, cancellationToken)
            : new GarmentImageInput([], "image/png");

        var usageId = await ReserveUsageAsync(claimedJob, token, status, cancellationToken);
        var started = Stopwatch.GetTimestamp();
        using var activity = new Activity("clothing.recognition").Start();
        VisionUsage? usage = null;
        string? error = null;
        try
        {
            var proposal = await provider.AnalyseAsync(input, cancellationToken);
            usage = proposal.Usage;
            var fields = ClothingSuggestionValidator.Parse(proposal.Json);
            await CompleteAsync(claimedJob, token, baseVersion, status, fields, cancellationToken);
        }
        catch (VisionProviderException exception) { error = exception.Code; throw; }
        catch (OperationCanceledException) { error = "vision_cancelled"; throw; }
        catch { error = "vision_processing_failed"; throw; }
        finally
        {
            var elapsed = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            await FinishUsageAsync(claimedJob.OwnerId, usageId, elapsed, usage, error);
            logger.LogInformation("Recognition operation: provider={Provider}; durationMs={Duration}; inputTokens={InputTokens}; outputTokens={OutputTokens}; code={Code}; traceId={TraceId}",
                status.Provider, elapsed, usage?.InputTokens, usage?.OutputTokens, error ?? "ok", activity?.TraceId.ToString());
        }
    }

    private async Task<GarmentImageInput> ImageInputAsync(string key, CancellationToken cancellationToken)
    {
        var prepared = await images.CreateRecognitionImageAsync(key, cancellationToken);
        try
        {
            if (prepared.Width > 1024 || prepared.Height > 1024 || prepared.ByteCount > options.MaxImageBytes)
                throw new VisionProviderException("vision_image_too_large", "The sanitized recognition image exceeds its bounded size.");
            await using var source = assets.OpenObject(prepared.StorageKey);
            using var destination = new MemoryStream();
            var buffer = new byte[16384];
            while (true)
            {
                var count = await source.ReadAsync(buffer, cancellationToken);
                if (count == 0) break;
                if (destination.Length + count > options.MaxImageBytes)
                    throw new VisionProviderException("vision_image_too_large", "The sanitized recognition image exceeds its bounded size.");
                await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            }
            return new GarmentImageInput(destination.ToArray(), "image/png");
        }
        finally { await assets.DeleteIfUnreferencedAsync(prepared.StorageKey, databaseOptions, timeProvider); }
    }

    private async Task<Guid> ReserveUsageAsync(ProcessingJob job, Guid token, VisionProviderStatus status, CancellationToken cancellationToken)
    {
        await using var database = new WardrobeDbContext(databaseOptions, new FixedOwner(job.OwnerId), timeProvider);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var fenced = await database.ProcessingJobs.Where(row => row.Id == job.Id && row.LeaseToken == token &&
                row.Status == ProcessingStatus.Running && row.LeaseUntilUtc > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UpdatedUtc, now), cancellationToken);
        if (fenced != 1) throw new VisionProviderException("vision_lease_expired", "The recognition lease expired before a provider call could start.");
        var record = new ProviderCallRecord
        {
            OwnerId = job.OwnerId, JobId = job.Id, ProviderName = status.Provider,
            ModelId = status.ModelId, IsExternal = status.SendsPhotos
        };
        database.ProviderCalls.Add(record);
        // Insert first to acquire the SQLite write lock before counting/reserving quota.
        await database.SaveChangesAsync(cancellationToken);
        if (record.IsExternal)
        {
            var since = timeProvider.GetUtcNow().UtcDateTime.AddHours(-1);
            var calls = database.ProviderCalls.Where(row => row.IsExternal && row.CreatedUtc > since);
            if (await calls.CountAsync(cancellationToken) > options.MaxCallsPerHour)
            {
                var oldest = await calls.OrderBy(row => row.CreatedUtc).Select(row => row.CreatedUtc).FirstAsync(cancellationToken);
                var retry = oldest.AddHours(1).AddSeconds(1) - timeProvider.GetUtcNow().UtcDateTime;
                throw new VisionProviderException("vision_budget_exhausted", "The hourly cloud recognition budget has been reached.",
                    true, retry > TimeSpan.Zero ? retry : TimeSpan.FromSeconds(1));
            }
        }
        await transaction.CommitAsync(cancellationToken);
        return record.Id;
    }

    private async Task FinishUsageAsync(Guid ownerId, Guid id, long duration, VisionUsage? usage, string? code)
    {
        try
        {
            await using var database = new WardrobeDbContext(databaseOptions, new FixedOwner(ownerId), timeProvider);
            var now = timeProvider.GetUtcNow().UtcDateTime;
            await database.ProviderCalls.Where(row => row.Id == id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.CompletedUtc, (DateTime?)now)
                    .SetProperty(row => row.DurationMilliseconds, (long?)Math.Max(0, duration))
                    .SetProperty(row => row.InputTokens, usage == null ? null : usage.InputTokens)
                    .SetProperty(row => row.OutputTokens, usage == null ? null : usage.OutputTokens)
                    .SetProperty(row => row.SafeErrorCode, code));
        }
        catch
        {
            // The reserved call remains counted even if recording its outcome fails.
            logger.LogWarning("Recognition usage outcome could not be saved; no provider payload is logged.");
        }
    }

    private async Task CompleteAsync(ProcessingJob claim, Guid token, long baseVersion, VisionProviderStatus status,
        ClothingSuggestionFields fields, CancellationToken cancellationToken)
    {
        await using var database = new WardrobeDbContext(databaseOptions, new FixedOwner(claim.OwnerId), timeProvider);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var fenced = await database.ProcessingJobs.Where(row => row.Id == claim.Id &&
                row.Status == ProcessingStatus.Running && row.LeaseToken == token)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UpdatedUtc, now), cancellationToken);
        if (fenced != 1) return;
        var job = await database.ProcessingJobs.SingleAsync(row => row.Id == claim.Id, cancellationToken);
        var item = await database.ClothingItems.SingleAsync(row => row.Id == claim.ItemId, cancellationToken);
        var reviewVersion = baseVersion;
        if (item.Version == baseVersion && item.ReviewState != ReviewState.Ready && item.ArchivedUtc is null)
        {
            if (item.ReviewState != ReviewState.NeedsReview)
            {
                item.ReviewState = ReviewState.NeedsReview;
                reviewVersion = checked(item.Version + 1);
            }
        }
        database.ClothingSuggestions.Add(new ClothingSuggestion
        {
            OwnerId = claim.OwnerId, ItemId = item.Id, JobId = job.Id, GenerationId = token,
            BaseItemVersion = reviewVersion, Source = status.Mode == "fake" ? "Fake" : "AI",
            ProviderName = status.Provider, ModelId = status.ModelId, SchemaVersion = 1,
            SuggestedFieldsJson = ClothingSuggestionValidator.Serialize(fields)
        });
        job.Status = ProcessingStatus.Succeeded;
        job.CompletedUtc = now;
        job.ErrorCode = null;
        job.SafeErrorMessage = null;
        job.LeaseUntilUtc = null;
        job.LeaseToken = null;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Images;
using Wardrobe.Application.Security;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Images;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Storage;
using Wardrobe.Application.Recognition;

namespace Wardrobe.Infrastructure.Wardrobe;

public sealed class ClothingUpload(
    WardrobeDbContext database, DbContextOptions<WardrobeDbContext> databaseOptions,
    ICurrentOwner currentOwner, PrivateDataDirectory directory, PrivateAssetStore assets,
    IImageProcessor processor, IBackgroundRemovalProcessor backgroundRemoval, IClothingVisionProvider vision,
    IClothingCatalog catalog, WardrobeMediaOptions options, TimeProvider timeProvider) : IClothingUpload
{
    public async Task<ClothingDetail> UploadAsync(UploadContent upload, CancellationToken cancellationToken)
    {
        var ownerId = currentOwner.OwnerId ?? throw new WardrobeRequestException(401, "authentication_required", "Sign in to continue.");
        if (upload.IdempotencyKey == Guid.Empty)
            throw new WardrobeRequestException(400, "idempotency_key_required", "Supply an upload idempotency UUID.");
        directory.RequireDatabase();
        var name = ClothingMetadataEdits.Text(upload.Name, 160) ?? "Untitled garment";
        var staged = await assets.StageUploadAsync(upload.Content, cancellationToken);
        PreparedImage? image = null;
        Guid? token = null;
        var committed = false;
        try
        {
            var requestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                staged.Hash + ":" + JsonSerializer.Serialize(name)))).ToLowerInvariant();
            var reservation = await ReserveAsync(ownerId, upload.IdempotencyKey, requestHash, cancellationToken);
            if (reservation.ItemId is Guid existingId)
                return await catalog.GetAsync(existingId, cancellationToken);
            token = reservation.Token;

            using var processingTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            processingTimeout.CancelAfter(TimeSpan.FromSeconds(options.JobTimeoutSeconds));
            image = await processor.SanitiseOriginalAsync(staged.Path, processingTimeout.Token);
            var resultId = await FinalizeAsync(ownerId, upload.IdempotencyKey, reservation.Token, name, image, cancellationToken);
            committed = true;
            return await catalog.GetAsync(resultId, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new WardrobeRequestException(504, "image_processing_timeout", "Image processing took too long. Retry the same upload key.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new WardrobeRequestException(503, "private_storage_unavailable", "Private image storage is unavailable. Check the host's data directory and free space.");
        }
        finally
        {
            assets.DeleteStage(staged.Path);
            if (!committed && image is not null)
                await assets.DeleteIfUnreferencedAsync(image.StorageKey, databaseOptions, timeProvider);
            if (!committed && token is Guid leaseToken)
                await ReleaseAsync(upload.IdempotencyKey, leaseToken);
        }
    }

    private async Task<Reservation> ReserveAsync(Guid ownerId, Guid key, string hash, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await database.UploadAttempts.Where(row => row.IdempotencyKey == key && row.ExpiresUtc <= now)
            .ExecuteDeleteAsync(cancellationToken);
        var existing = await database.UploadAttempts.AsNoTracking()
            .SingleOrDefaultAsync(row => row.IdempotencyKey == key, cancellationToken);
        if (existing is null)
        {
            var attempt = new UploadAttempt
            {
                OwnerId = ownerId, IdempotencyKey = key, RequestHash = hash, LeaseToken = Guid.NewGuid(),
                LeaseUntilUtc = now.AddMinutes(options.UploadLeaseMinutes), ExpiresUtc = now.AddHours(options.IdempotencyHours)
            };
            database.UploadAttempts.Add(attempt);
            try
            {
                await database.SaveChangesAsync(cancellationToken);
                return new Reservation(attempt.LeaseToken!.Value, null);
            }
            catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: 19 })
            {
                database.Entry(attempt).State = EntityState.Detached;
                existing = await database.UploadAttempts.AsNoTracking()
                    .SingleOrDefaultAsync(row => row.IdempotencyKey == key, cancellationToken);
                if (existing is null) throw;
            }
        }
        if (!string.Equals(existing.RequestHash, hash, StringComparison.Ordinal))
            throw new WardrobeRequestException(409, "idempotency_conflict", "This upload key was already used with different content or a different name.");
        if (existing.ItemId is Guid itemId) return new Reservation(Guid.Empty, itemId);
        if (existing.LeaseUntilUtc is DateTime until && until > now)
            throw InProgress();

        var token = Guid.NewGuid();
        var changed = await database.UploadAttempts.Where(row => row.Id == existing.Id && row.ItemId == null &&
                (row.LeaseUntilUtc == null || row.LeaseUntilUtc <= now))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.LeaseToken, (Guid?)token)
                .SetProperty(row => row.LeaseUntilUtc, (DateTime?)now.AddMinutes(options.UploadLeaseMinutes))
                .SetProperty(row => row.UpdatedUtc, now), cancellationToken);
        if (changed != 1) throw InProgress();
        return new Reservation(token, null);
    }

    private async Task<Guid> FinalizeAsync(Guid ownerId, Guid key, Guid token, string name, PreparedImage image,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        // Fence the reservation before linking files or rows; stale requests cannot finish over a new lease.
        var changed = await database.UploadAttempts.Where(row => row.IdempotencyKey == key && row.ItemId == null && row.LeaseToken == token)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UpdatedUtc, now), cancellationToken);
        if (changed != 1) throw InProgress();
        // The first reservation can still be tracked; reload so its concurrency token reflects any lease update.
        var attempt = await database.UploadAttempts.SingleAsync(row => row.IdempotencyKey == key, cancellationToken);
        await database.Entry(attempt).ReloadAsync(cancellationToken);

        var item = new ClothingItem { OwnerId = ownerId, Name = name };
        database.ClothingItems.Add(item);
        database.ClothingImages.Add(new ClothingImage
        {
            OwnerId = ownerId, ItemId = item.Id, Kind = ImageKind.Original, StorageKey = image.StorageKey,
            MimeType = "image/png", Width = image.Width, Height = image.Height, ByteCount = image.ByteCount,
            Sha256 = image.Sha256, IsPrimary = true
        });
        database.ProcessingJobs.Add(new ProcessingJob
        {
            OwnerId = ownerId, ItemId = item.Id, Operation = ProcessingOperation.Thumbnail,
            MaxAttempts = options.MaxJobAttempts, NextAttemptUtc = now
        });
        database.ProcessingJobs.Add(new ProcessingJob
        {
            OwnerId = ownerId, ItemId = item.Id, Operation = ProcessingOperation.BackgroundRemoval,
            Status = backgroundRemoval.IsAvailable ? ProcessingStatus.Pending : ProcessingStatus.Failed,
            MaxAttempts = options.MaxJobAttempts, NextAttemptUtc = now,
            CompletedUtc = backgroundRemoval.IsAvailable ? null : now,
            ErrorCode = backgroundRemoval.IsAvailable ? null : backgroundRemoval.UnavailableCode,
            SafeErrorMessage = backgroundRemoval.IsAvailable ? null : "Background removal is unavailable. Use the original image."
        });
        database.ProcessingJobs.Add(new ProcessingJob
        {
            OwnerId = ownerId, ItemId = item.Id, Operation = ProcessingOperation.Tagging,
            Status = vision.Status.IsAvailable ? ProcessingStatus.Pending : ProcessingStatus.Failed,
            MaxAttempts = options.MaxJobAttempts, NextAttemptUtc = now,
            CompletedUtc = vision.Status.IsAvailable ? null : now,
            ErrorCode = vision.Status.IsAvailable ? null : vision.Status.UnavailableCode,
            SafeErrorMessage = vision.Status.IsAvailable ? null : vision.Status.SafeMessage
        });
        attempt.ItemId = item.Id;
        attempt.LeaseToken = null;
        attempt.LeaseUntilUtc = null;
        attempt.ExpiresUtc = now.AddHours(options.IdempotencyHours);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return item.Id;
    }

    private async Task ReleaseAsync(Guid key, Guid token)
    {
        try
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            await database.UploadAttempts.Where(row => row.IdempotencyKey == key && row.ItemId == null && row.LeaseToken == token)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.LeaseToken, (Guid?)null)
                    .SetProperty(row => row.LeaseUntilUtc, (DateTime?)now).SetProperty(row => row.UpdatedUtc, now));
        }
        catch (Exception) { /* An abandoned lease remains recoverable after expiry. */ }
    }

    private static WardrobeRequestException InProgress() =>
        new(409, "upload_in_progress", "This upload is already processing. Retry the same key after a short wait.");

    private readonly record struct Reservation(Guid Token, Guid? ItemId);
}

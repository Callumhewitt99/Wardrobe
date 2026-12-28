using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Images;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Security;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Images;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Recognition;

namespace Wardrobe.Infrastructure.Wardrobe;

public sealed class ClothingCatalog(
    WardrobeDbContext database, ICurrentOwner currentOwner, PrivateAssetStore assets,
    IBackgroundRemovalProcessor backgroundRemoval, IClothingVisionProvider vision,
    WardrobeMediaOptions options, TimeProvider timeProvider) : IClothingCatalog
{
    public async Task<PagedResponse<ClothingSummary>> ListAsync(ClothingQuery query, CancellationToken cancellationToken)
    {
        RequireOwner();
        if (query.Page < 1 || query.PageSize is < 1 or > 100 || (long)(query.Page - 1) * query.PageSize > int.MaxValue)
            throw new WardrobeRequestException(400, "invalid_pagination", "Use a positive page and a page size from 1 to 100.");
        var search = ClothingMetadataEdits.Text(query.Search, 200);
        var rows = database.ClothingItems.AsNoTracking();
        if (query.Season is Season season)
        {
            if (!Enum.IsDefined(season)) throw InvalidFilter();
            var name = season.ToString();
            var includeAllSeason = season is Season.Spring or Season.Summer or Season.Autumn or Season.Winter;
            // Static SQL with bound values; EF still composes the context's owner filter.
            rows = database.ClothingItems.FromSqlInterpolated($"""
                SELECT * FROM "ClothingItems"
                WHERE EXISTS (SELECT 1 FROM json_each("Seasons")
                    WHERE value = {name} OR ({includeAllSeason} AND value = 'AllSeason'))
                """).AsNoTracking();
        }
        if (!query.IncludeArchived) rows = rows.Where(row => row.ArchivedUtc == null);
        if (query.FavouritesOnly) rows = rows.Where(row => row.IsFavourite);
        if (query.Category is ClothingCategory category) { Check(category); rows = rows.Where(row => row.Category == category); }
        if (query.Colour is Colour colour) { Check(colour); rows = rows.Where(row => row.PrimaryColour == colour || row.SecondaryColour == colour); }
        if (query.Formality is Formality formality) { Check(formality); rows = rows.Where(row => row.Formality == formality); }
        if (query.Availability is Availability availability) { Check(availability); rows = rows.Where(row => row.Availability == availability); }
        if (query.ReviewState is ReviewState review) { Check(review); rows = rows.Where(row => row.ReviewState == review); }
        if (search is not null)
        {
            var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            rows = rows.Where(row => EF.Functions.Like(row.Name, pattern, "\\") ||
                (row.Brand != null && EF.Functions.Like(row.Brand, pattern, "\\")) ||
                (row.Subcategory != null && EF.Functions.Like(row.Subcategory, pattern, "\\")));
        }
        var count = await rows.CountAsync(cancellationToken);
        var page = await rows.OrderByDescending(row => row.CreatedUtc).ThenByDescending(row => row.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);
        var ids = page.Select(row => row.Id).ToArray();
        var images = await database.ClothingImages.AsNoTracking().Where(row => ids.Contains(row.ItemId) &&
            (row.Kind == ImageKind.Thumbnail || row.Kind == ImageKind.Original)).ToListAsync(cancellationToken);
        return new PagedResponse<ClothingSummary>(page.Select(row =>
        {
            var image = images.FirstOrDefault(candidate => candidate.ItemId == row.Id && candidate.Kind == ImageKind.Thumbnail)
                ?? images.FirstOrDefault(candidate => candidate.ItemId == row.Id && candidate.Kind == ImageKind.Original);
            return new ClothingSummary(row.Id, row.Name, row.Category, row.PrimaryColour, row.Formality,
                row.Availability, row.ReviewState, image is null ? null : ImageUrl(image.Id), row.Version, row.IsFavourite);
        }).ToArray(), query.Page, query.PageSize, count);
    }

    public async Task<ClothingDetail> GetAsync(Guid itemId, CancellationToken cancellationToken)
    {
        RequireOwner();
        var item = await database.ClothingItems.AsNoTracking().SingleOrDefaultAsync(row => row.Id == itemId, cancellationToken)
            ?? throw NotFound();
        var images = await database.ClothingImages.AsNoTracking().Where(row => row.ItemId == itemId)
            .OrderBy(row => row.Kind).Select(row => new ImageSummary(row.Id, row.Kind, ImageUrl(row.Id),
                row.MimeType, row.Width, row.Height, row.ByteCount)).ToListAsync(cancellationToken);
        var jobs = await JobsForItemAsync(itemId, cancellationToken);
        var suggestions = await database.ClothingSuggestions.AsNoTracking().Where(row => row.ItemId == itemId)
            .OrderByDescending(row => row.CreatedUtc).ThenByDescending(row => row.Id).Take(20).ToListAsync(cancellationToken);
        return new ClothingDetail(item.Id, item.Name, item.Category, item.Subcategory, item.Brand, item.SizeLabel,
            item.Material, item.PrimaryColour, item.SecondaryColour, item.Formality, item.Seasons.ToArray(), item.Warmth,
            item.Availability, item.ReviewState, item.Notes, item.PurchasePriceMinor, item.CurrencyCode, item.CreatedUtc,
            item.UpdatedUtc, item.ArchivedUtc, item.Version, images, jobs,
            suggestions.Select(row => SuggestionViews.Summary(row, item.Version)).ToArray(), item.IsFavourite);
    }

    public async Task<ClothingDetail> EditAsync(Guid itemId, ClothingPatch patch, bool approve, CancellationToken cancellationToken)
    {
        RequireOwner();
        var item = await database.ClothingItems.SingleOrDefaultAsync(row => row.Id == itemId, cancellationToken) ?? throw NotFound();
        ConcurrencyConflictException.RequireVersion(item.Version, patch.ExpectedVersion);
        ClothingMetadataEdits.Apply(item, patch, approve);
        database.Entry(item).Property(row => row.UpdatedUtc).IsModified = true;
        await database.SaveChangesAsync(cancellationToken);
        return await GetAsync(itemId, cancellationToken);
    }

    public async Task<ClothingDetail> SetArchivedAsync(Guid itemId, long expectedVersion, bool archived, CancellationToken cancellationToken)
    {
        RequireOwner();
        var item = await database.ClothingItems.SingleOrDefaultAsync(row => row.Id == itemId, cancellationToken) ?? throw NotFound();
        ConcurrencyConflictException.RequireVersion(item.Version, expectedVersion);
        item.ArchivedUtc = archived ? item.ArchivedUtc ?? timeProvider.GetUtcNow().UtcDateTime : null;
        database.Entry(item).Property(row => row.UpdatedUtc).IsModified = true;
        await database.SaveChangesAsync(cancellationToken);
        return await GetAsync(itemId, cancellationToken);
    }

    public async Task<ClothingDetail> SetFavouriteAsync(Guid itemId, FavouriteUpdate request, CancellationToken cancellationToken)
    {
        RequireOwner();
        var item = await database.ClothingItems.SingleOrDefaultAsync(row => row.Id == itemId, cancellationToken)
            ?? throw NotFound();
        ConcurrencyConflictException.RequireVersion(item.Version, request.ExpectedVersion);
        if (item.IsFavourite != request.IsFavourite)
        {
            item.IsFavourite = request.IsFavourite;
            await database.SaveChangesAsync(cancellationToken);
        }
        return await GetAsync(itemId, cancellationToken);
    }

    public async Task SetLaundryAsync(LaundryUpdate request, CancellationToken cancellationToken)
    {
        RequireOwner();
        if (request.Items is not { Count: >= 1 and <= 50 } ||
            request.Items.Any(item => item is null || item.Id == Guid.Empty || item.ExpectedVersion < 1) ||
            request.Items.Select(item => item.Id).Distinct().Count() != request.Items.Count)
            throw new WardrobeRequestException(400, "invalid_laundry_selection", "Select 1–50 distinct garments with current versions.");

        var ids = request.Items.Select(item => item.Id).ToArray();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var items = await database.ClothingItems.Where(item => ids.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        if (items.Count != ids.Length) throw NotFound();
        var target = request.InLaundry ? Availability.Laundry : Availability.Available;
        var source = request.InLaundry ? Availability.Available : Availability.Laundry;

        foreach (var selection in request.Items)
        {
            var item = items[selection.Id];
            ConcurrencyConflictException.RequireVersion(item.Version, selection.ExpectedVersion);
            if (item.ArchivedUtc is not null || item.Availability != source)
                throw new WardrobeRequestException(409, "invalid_laundry_state", "Reload and select garments eligible for this laundry change.");
            item.Availability = target;
        }
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<JobSummary>> JobsAsync(Guid itemId, CancellationToken cancellationToken)
    {
        RequireOwner();
        if (!await database.ClothingItems.AnyAsync(row => row.Id == itemId, cancellationToken)) throw NotFound();
        return await JobsForItemAsync(itemId, cancellationToken);
    }

    public async Task<JobSummary> RetryAsync(Guid itemId, ProcessingOperation operation, CancellationToken cancellationToken)
    {
        RequireOwner();
        if (!await database.ClothingItems.AnyAsync(row => row.Id == itemId, cancellationToken)) throw NotFound();
        if (!Enum.IsDefined(operation)) throw InvalidFilter();
        if (operation == ProcessingOperation.Tagging && !vision.Status.IsAvailable)
            throw new WardrobeRequestException(503, vision.Status.UnavailableCode!, vision.Status.SafeMessage!);
        if (operation == ProcessingOperation.BackgroundRemoval && backgroundRemoval.Status is { IsAvailable: false } removal)
            throw new WardrobeRequestException(503, removal.UnavailableCode!, removal.Detail);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var job = await database.ProcessingJobs.SingleOrDefaultAsync(row => row.ItemId == itemId && row.Operation == operation, cancellationToken);
        if (job is null && operation is (ProcessingOperation.Tagging or ProcessingOperation.BackgroundRemoval))
        {
            job = new ProcessingJob
            {
                OwnerId = currentOwner.OwnerId!.Value, ItemId = itemId, Operation = operation,
                MaxAttempts = options.MaxJobAttempts, NextAttemptUtc = timeProvider.GetUtcNow().UtcDateTime
            };
            database.ProcessingJobs.Add(job);
        }
        else if (job is null) throw NotFound();
        else if (job.Status is not (ProcessingStatus.Failed or ProcessingStatus.Cancelled) &&
                 !(operation == ProcessingOperation.Tagging && job.Status == ProcessingStatus.Succeeded))
            throw new WardrobeRequestException(409, "job_not_retryable", "Only a failed or cancelled operation can be retried.");
        job.Status = ProcessingStatus.Pending;
        job.AttemptCount = 0;
        job.MaxAttempts = options.MaxJobAttempts;
        job.NextAttemptUtc = timeProvider.GetUtcNow().UtcDateTime;
        job.CompletedUtc = null;
        job.LeaseUntilUtc = null;
        job.LeaseToken = null;
        job.ErrorCode = null;
        job.SafeErrorMessage = null;
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            throw new WardrobeRequestException(409, "job_already_queued", "This operation already has a current job. Refresh its status.");
        }
        await transaction.CommitAsync(cancellationToken);
        return Summary(job);
    }

    public async Task<ImageContent> OpenImageAsync(Guid imageId, CancellationToken cancellationToken)
    {
        RequireOwner();
        var image = await database.ClothingImages.AsNoTracking().SingleOrDefaultAsync(row => row.Id == imageId, cancellationToken)
            ?? throw NotFound();
        try { return new ImageContent(assets.OpenObject(image.StorageKey), image.MimeType); }
        catch (FileNotFoundException) { throw NotFound(); }
        catch (DirectoryNotFoundException) { throw NotFound(); }
    }

    private async Task<IReadOnlyList<JobSummary>> JobsForItemAsync(Guid itemId, CancellationToken cancellationToken)
    {
        var jobs = await database.ProcessingJobs.AsNoTracking().Where(row => row.ItemId == itemId)
            .OrderBy(row => row.CreatedUtc).ThenBy(row => row.Id).ToListAsync(cancellationToken);
        return jobs.Select(Summary).ToArray();
    }

    internal static JobSummary Summary(ProcessingJob row) => new(row.Id, row.Operation, row.Status, row.AttemptCount,
        row.MaxAttempts, row.NextAttemptUtc, row.ErrorCode, row.SafeErrorMessage, row.CompletedUtc);

    internal static string ImageUrl(Guid id) => "/api/v1/images/" + id.ToString("D");
    private void RequireOwner() { if (currentOwner.OwnerId is null) throw new WardrobeRequestException(401, "authentication_required", "Sign in to continue."); }
    private static WardrobeRequestException NotFound() => new(404, "not_found", "The requested resource was not found.");
    private static WardrobeRequestException InvalidFilter() => new(400, "invalid_filter", "Choose a supported filter or operation.");
    private static void Check<T>(T value) where T : struct, Enum { if (!Enum.IsDefined(value)) throw InvalidFilter(); }
}

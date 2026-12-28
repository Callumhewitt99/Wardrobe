using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Wardrobe;

namespace Wardrobe.Infrastructure.Styling;

public sealed class WearHistory(WardrobeDbContext database, ICurrentOwner currentOwner) : IWearHistory
{
    public async Task<WearSummary> RecordAsync(RecordWearRequest request, CancellationToken cancellationToken)
    {
        if (request.WornDate == default || request.OutfitId.HasValue == (request.ItemIds is not null))
            throw OutfitCatalog.Invalid("Supply a wear date and either one outfit ID or a set of garment IDs.");
        var wear = new WearEvent
        {
            OwnerId = currentOwner.OwnerId ?? throw OutfitCatalog.NotFound(), OutfitId = request.OutfitId,
            WornDate = request.WornDate, Notes = ClothingMetadataEdits.Text(request.Notes, 2000)
        };
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        Guid[] ids;
        if (request.OutfitId is Guid outfitId)
        {
            if (!await database.Outfits.AnyAsync(row => row.Id == outfitId, cancellationToken))
                throw OutfitCatalog.NotFound();
            ids = await database.OutfitItems.Where(row => row.OutfitId == outfitId).OrderBy(row => row.ClothingItemId)
                .Select(row => row.ClothingItemId).ToArrayAsync(cancellationToken);
        }
        else ids = request.ItemIds!.ToArray();

        if (ids.Length is < 1 or > OutfitRules.MaxItems || ids.Any(id => id == Guid.Empty) ||
            ids.Distinct().Count() != ids.Length)
            throw OutfitCatalog.Invalid("Wear events require one to ten distinct garment IDs.");
        if (await database.ClothingItems.CountAsync(row => ids.Contains(row.Id), cancellationToken) != ids.Length)
            throw OutfitCatalog.NotFound();
        database.WearEvents.Add(wear);
        database.WearEventItems.AddRange(ids.Select(id => new WearEventItem
        {
            OwnerId = wear.OwnerId, WearEventId = wear.Id, ClothingItemId = id
        }));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Summary(wear, ids.Order().ToArray());
    }

    public async Task<PagedResponse<WearSummary>> ListAsync(Guid? outfitId, Guid? clothingItemId, DateOnly? from,
        DateOnly? through, int page, int pageSize, CancellationToken cancellationToken)
    {
        OutfitCatalog.RequirePage(page, pageSize);
        if (from > through) throw OutfitCatalog.Invalid("The first date must be on or before the last date.");
        var query = database.WearEvents.AsNoTracking();
        if (outfitId is Guid outfit) query = query.Where(row => row.OutfitId == outfit);
        if (clothingItemId is Guid garment)
            query = query.Where(row => database.WearEventItems.Any(item => item.WearEventId == row.Id && item.ClothingItemId == garment));
        if (from is DateOnly start) query = query.Where(row => row.WornDate >= start);
        if (through is DateOnly end) query = query.Where(row => row.WornDate <= end);
        var count = await query.CountAsync(cancellationToken);
        var events = await query.OrderByDescending(row => row.WornDate).ThenByDescending(row => row.CreatedUtc)
            .ThenByDescending(row => row.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var ids = events.Select(row => row.Id).ToArray();
        var items = await database.WearEventItems.AsNoTracking().Where(row => ids.Contains(row.WearEventId))
            .OrderBy(row => row.ClothingItemId).ToListAsync(cancellationToken);
        var byEvent = items.ToLookup(row => row.WearEventId, row => row.ClothingItemId);
        return new PagedResponse<WearSummary>(events.Select(row => Summary(row, byEvent[row.Id].ToArray())).ToArray(),
            page, pageSize, count);
    }

    private static WearSummary Summary(WearEvent row, IReadOnlyList<Guid> ids) =>
        new(row.Id, row.WornDate, row.OutfitId, ids, row.Notes, row.CreatedUtc);
}

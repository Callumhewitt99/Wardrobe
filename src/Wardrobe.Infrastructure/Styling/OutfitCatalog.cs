using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Wardrobe;

namespace Wardrobe.Infrastructure.Styling;

public sealed class OutfitCatalog(WardrobeDbContext database, ICurrentOwner currentOwner) : IOutfitCatalog
{
    private static readonly JsonSerializerOptions Json = CreateSerializer();

    public async Task<PagedResponse<OutfitDetail>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        RequirePage(page, pageSize);
        var outfits = database.Outfits.AsNoTracking();
        var count = await outfits.CountAsync(cancellationToken);
        var rows = await outfits.OrderByDescending(row => row.CreatedUtc).ThenByDescending(row => row.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResponse<OutfitDetail>(await DetailsAsync(rows, cancellationToken), page, pageSize, count);
    }

    public async Task<OutfitDetail> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var outfit = await database.Outfits.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
            ?? throw NotFound();
        return (await DetailsAsync([outfit], cancellationToken))[0];
    }

    public async Task<OutfitDetail> SaveAsync(SaveOutfitRequest request, CancellationToken cancellationToken)
    {
        OutfitRules.ValidateWeather(request.Weather);
        if (request.DressCode is Formality dressCode && !Enum.IsDefined(dressCode) || !Enum.IsDefined(request.Source))
            throw Invalid("Choose a supported dress code and source.");
        var outfit = new Outfit
        {
            OwnerId = currentOwner.OwnerId ?? throw NotFound(),
            Name = RequiredText(request.Name, 160, "outfit name"),
            Occasion = RequiredText(request.Occasion, 500, "occasion"),
            Explanation = ClothingMetadataEdits.Text(request.Explanation, 2000) ?? "",
            Notes = ClothingMetadataEdits.Text(request.Notes, 2000),
            WeatherContextJson = request.Weather is null ? null : JsonSerializer.Serialize(request.Weather, Json),
            DressCode = request.DressCode,
            Source = request.Source
        };
        // SQLite starts a non-deferred serializable transaction. Eligibility stays fixed through the write.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await CheckSelectionsAsync(request.Items, cancellationToken);
        database.Outfits.Add(outfit);
        AddSelections(outfit, request.Items);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(outfit.Id, cancellationToken);
    }

    public async Task<OutfitDetail> EditAsync(Guid id, OutfitEdit edit, CancellationToken cancellationToken)
    {
        if (edit.ExpectedVersion < 1) throw Invalid("Supply the current outfit version.");
        if (edit.Name is null && !edit.IncludesNotes && edit.Items is null)
            throw Invalid("Supply a name, notes or a replacement selection.");
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var outfit = await database.Outfits.SingleOrDefaultAsync(row => row.Id == id, cancellationToken) ?? throw NotFound();
        ConcurrencyConflictException.RequireVersion(outfit.Version, edit.ExpectedVersion);
        if (edit.Name is not null) outfit.Name = RequiredText(edit.Name, 160, "outfit name");
        if (edit.IncludesNotes) outfit.Notes = ClothingMetadataEdits.Text(edit.Notes, 2000);
        if (edit.Items is not null)
        {
            await CheckSelectionsAsync(edit.Items, cancellationToken);
            // Remove old rows first so slot swaps cannot trip the unique slot index midway through the write.
            await database.OutfitItems.Where(row => row.OutfitId == id).ExecuteDeleteAsync(cancellationToken);
            AddSelections(outfit, edit.Items);
        }
        database.Entry(outfit).Property(row => row.UpdatedUtc).IsModified = true;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
    {
        if (expectedVersion < 1) throw Invalid("Supply the current outfit version.");
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var outfit = await database.Outfits.SingleOrDefaultAsync(row => row.Id == id, cancellationToken) ?? throw NotFound();
        ConcurrencyConflictException.RequireVersion(outfit.Version, expectedVersion);
        await database.WearEvents.Where(row => row.OutfitId == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.OutfitId, (Guid?)null), cancellationToken);
        database.Outfits.Remove(outfit);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task CheckSelectionsAsync(IReadOnlyList<OutfitSelection>? items, CancellationToken cancellationToken)
    {
        if (items is null || items.Count is < 2 or > OutfitRules.MaxItems || items.Any(item => item is null))
            throw Invalid("Supply two to ten garment selections.");
        var ids = items.Select(item => item.ClothingItemId).Distinct().ToArray();
        var owned = await database.ClothingItems.AsNoTracking().Where(OutfitRules.Eligible)
            .Where(item => ids.Contains(item.Id)).Select(item => new { item.Id, item.Category })
            .ToListAsync(cancellationToken);
        if (owned.Count != ids.Length)
            throw new OutfitSelectionException(422, "outfit_items_unavailable",
                "Each selected garment must be ready, available and active in your wardrobe. Refresh your selection.");
        var problem = OutfitRules.Validate(items, owned.ToDictionary(item => item.Id, item => item.Category));
        if (problem is not null) throw new OutfitSelectionException(422, "invalid_outfit", problem);
    }

    private void AddSelections(Outfit outfit, IReadOnlyList<OutfitSelection> items)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var selection = items[index];
            database.OutfitItems.Add(new OutfitItem
            {
                OwnerId = outfit.OwnerId, OutfitId = outfit.Id, ClothingItemId = selection.ClothingItemId,
                Slot = selection.Slot, IsLocked = selection.IsLocked, SortOrder = index
            });
        }
    }

    private async Task<IReadOnlyList<OutfitDetail>> DetailsAsync(IReadOnlyList<Outfit> outfits, CancellationToken cancellationToken)
    {
        if (outfits.Count == 0) return [];
        var ids = outfits.Select(item => item.Id).ToArray();
        var selections = await database.OutfitItems.AsNoTracking().Where(item => ids.Contains(item.OutfitId))
            .OrderBy(item => item.SortOrder).ThenBy(item => item.ClothingItemId).ToListAsync(cancellationToken);
        var garments = await OutfitViews.LoadAsync(database, selections.Select(item => item.ClothingItemId).Distinct().ToArray(), cancellationToken);
        var byOutfit = selections.ToLookup(item => item.OutfitId);
        return outfits.Select(row =>
        {
            var items = byOutfit[row.Id].Where(item => garments.ContainsKey(item.ClothingItemId)).Select(item =>
                OutfitViews.Garment(garments[item.ClothingItemId], new OutfitSelection(item.ClothingItemId, item.Slot, item.IsLocked))).ToArray();
            var warnings = OutfitViews.Warnings(items).ToList();
            if (items.Length == 0 || items.Length != byOutfit[row.Id].Count() ||
                OutfitRules.Validate(items.Select(item => new OutfitSelection(item.ClothingItemId, item.Slot)).ToArray(),
                    items.ToDictionary(item => item.ClothingItemId, item => item.Category)) is not null)
                warnings.Add("The saved selection no longer covers compatible outfit slots. Review it before reusing it.");
            return new OutfitDetail(row.Id, row.Name, row.Occasion, row.DressCode,
                row.WeatherContextJson is null ? null : JsonSerializer.Deserialize<ManualWeather>(row.WeatherContextJson, Json),
                row.Explanation, row.Notes, row.Source, row.Version, row.CreatedUtc, row.UpdatedUtc, items, warnings);
        }).ToArray();
    }

    internal static void RequirePage(int page, int pageSize)
    {
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100) throw Invalid("Use a valid page and a page size from 1 to 100.");
    }

    internal static WardrobeRequestException NotFound() => new(404, "not_found", "The requested resource was not found.");
    internal static WardrobeRequestException Invalid(string message) => new(400, "validation_failed", message);
    internal static string RequiredText(string? value, int limit, string field) =>
        ClothingMetadataEdits.Text(value, limit) ?? throw Invalid($"The {field} is required.");

    private static JsonSerializerOptions CreateSerializer()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }
}

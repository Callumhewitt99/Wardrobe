using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Styling;
using Wardrobe.Infrastructure.Wardrobe;

namespace Wardrobe.Infrastructure.Trips;

[method: JsonConstructor]
internal sealed record DayStyle(DateOnly Date, Formality? DressCode, string? EveningActivityNotes, Formality? EveningDressCode);

[method: JsonConstructor]
internal sealed record TripSettings(TripPreferences Preferences, IReadOnlyList<DayStyle> DayStyles, TripPlanInfo? Plan);

internal static class TripState
{
    private static readonly JsonSerializerOptions Json = CreateSerializer();

    public static TripSettings Settings(Trip trip)
    {
        if (trip.PreferencesJson is not string stored) return new(new TripPreferences(), [], null);
        using var document = JsonDocument.Parse(stored);
        if (document.RootElement.TryGetProperty("preferences", out _))
            return document.RootElement.Deserialize<TripSettings>(Json) ?? throw new InvalidOperationException("Trip settings are missing.");
        return new(document.RootElement.Deserialize<TripPreferences>(Json) ?? new TripPreferences(), [], null);
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);

    public static TripDayInput Input(TripDay day, DayStyle? style) =>
        new(day.Date, day.ActivityNotes, style?.DressCode,
            day.ManualWeatherJson is string weather ? JsonSerializer.Deserialize<TripWeather>(weather, Json) : null,
            style?.EveningActivityNotes, style?.EveningDressCode);

    public static async Task<TripDetail> ViewAsync(WardrobeDbContext database, Trip trip, CancellationToken cancellationToken)
    {
        var settings = Settings(trip);
        var days = await database.TripDays.AsNoTracking().Where(day => day.TripId == trip.Id)
            .OrderBy(day => day.Date).ToListAsync(cancellationToken);
        var dayIds = days.Select(day => day.Id).ToArray();
        var outfits = await database.TripDayOutfits.AsNoTracking().Where(outfit => dayIds.Contains(outfit.TripDayId))
            .OrderBy(outfit => outfit.SortOrder).ToListAsync(cancellationToken);
        var outfitIds = outfits.Select(outfit => outfit.Id).ToArray();
        var items = await database.TripDayOutfitItems.AsNoTracking().Where(item => outfitIds.Contains(item.TripDayOutfitId))
            .OrderBy(item => item.Slot).ThenBy(item => item.ClothingItemId).ToListAsync(cancellationToken);
        var packing = await database.PackingEntries.AsNoTracking().Where(entry => entry.TripId == trip.Id)
            .OrderBy(entry => entry.Source).ThenBy(entry => entry.CreatedUtc).ThenBy(entry => entry.Id).ToListAsync(cancellationToken);
        var clothingIds = items.Select(item => item.ClothingItemId)
            .Concat(packing.Where(entry => entry.ClothingItemId.HasValue).Select(entry => entry.ClothingItemId!.Value))
            .Distinct().ToArray();
        var garments = await OutfitViews.LoadAsync(database, clothingIds, cancellationToken);
        var byDay = outfits.ToLookup(outfit => outfit.TripDayId);
        var byOutfit = items.ToLookup(item => item.TripDayOutfitId);
        var styles = settings.DayStyles.ToDictionary(style => style.Date);
        var planned = days.SelectMany(day => byDay[day.Id].Select(outfit => new PlannedOutfit(day.Date,
            outfit.SortOrder, outfit.Explanation, byOutfit[outfit.Id]
                .Select(item => new OutfitSelection(item.ClothingItemId, item.Slot)).ToArray()))).ToArray();
        var useDates = TripPlanRules.UseDates(planned);
        var warnings = new List<string>();
        if (settings.Plan?.NeedsRegeneration == true)
            warnings.Add("Trip dates or planning inputs changed. Generate again to update the saved outfits.");
        if (garments.Count != clothingIds.Length || garments.Values.Any(garment => !garment.Eligible))
            warnings.Add("Some planned pieces are archived, unavailable or need review. The saved plan and packed state have been kept.");
        var currentCategories = garments.ToDictionary(pair => pair.Key, pair => pair.Value.Category);
        if (planned.Any(outfit => OutfitRules.Validate(outfit.Items, currentCategories) is not null))
            warnings.Add("A saved outfit no longer covers compatible slots. Review the wardrobe before regenerating.");
        var dayViews = days.Select(day =>
        {
            var input = Input(day, styles.GetValueOrDefault(day.Date));
            var outfitViews = byDay[day.Id].Select(outfit => new TripDayOutfitDetail(outfit.Id, outfit.Label, outfit.Explanation,
                outfit.SortOrder, byOutfit[outfit.Id].Where(item => garments.ContainsKey(item.ClothingItemId))
                    .Select(item => OutfitViews.Garment(garments[item.ClothingItemId],
                        new OutfitSelection(item.ClothingItemId, item.Slot))).ToArray())).ToArray();
            return new TripDayDetail(day.Id, day.Date, day.ActivityNotes, input.DressCode, input.Weather,
                input.EveningActivityNotes, input.EveningDressCode, outfitViews);
        }).ToArray();
        var packingViews = packing.Select(entry =>
        {
            if (entry.ClothingItemId is not Guid garmentId)
                return new PackingDetail(entry.Id, entry.Source, null, entry.ManualLabel ?? "", entry.Quantity,
                    entry.IsPacked, [], false, null);
            var garment = garments.GetValueOrDefault(garmentId);
            return new PackingDetail(entry.Id, entry.Source, garmentId, garment?.Name ?? "Wardrobe piece",
                entry.Quantity, entry.IsPacked, useDates.GetValueOrDefault(garmentId) ?? [], garment?.Eligible != true,
                garment?.ImageId is Guid imageId ? ClothingCatalog.ImageUrl(imageId) : null);
        }).ToArray();
        return new TripDetail(trip.Id, trip.Title, trip.Destination, trip.StartDate, trip.EndDate, trip.TimeZoneId,
            settings.Preferences, dayViews, packingViews, settings.Plan, warnings, trip.Version, trip.CreatedUtc, trip.UpdatedUtc);
    }

    public static IQueryable<Guid> SelectedGarmentIds(WardrobeDbContext database, Guid tripId) =>
        from day in database.TripDays
        join outfit in database.TripDayOutfits on day.Id equals outfit.TripDayId
        join item in database.TripDayOutfitItems on outfit.Id equals item.TripDayOutfitId
        where day.TripId == tripId
        select item.ClothingItemId;

    private static JsonSerializerOptions CreateSerializer()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }
}

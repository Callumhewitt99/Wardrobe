using Wardrobe.Application.Styling;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Trips;

public sealed record PlanSlot(DateOnly Date, int SortOrder, string Activity, Formality DressCode, ManualWeather? Weather);

public sealed record PlannedOutfit(DateOnly Date, int SortOrder, string Explanation, IReadOnlyList<OutfitSelection> Items);

public static class TripPlanRules
{
    public const int MaxDays = 14;
    public const int MaxOutfits = MaxDays * 2;
    public const int MaxDistinctItems = MaxOutfits * OutfitRules.MaxItems;

    public static DateOnly[] Dates(DateOnly start, DateOnly end)
    {
        var count = end.DayNumber - start.DayNumber + 1;
        if (start == default || count is < 1 or > MaxDays)
            throw new TripException(400, "invalid_trip_dates", "Choose a valid date range from one to fourteen inclusive calendar days.");
        return Enumerable.Range(0, count).Select(start.AddDays).ToArray();
    }

    public static IReadOnlyList<PlanSlot> Slots(IEnumerable<TripDayInput> days)
    {
        var result = new List<PlanSlot>();
        foreach (var day in days.OrderBy(day => day.Date))
        {
            result.Add(new PlanSlot(day.Date, 0, Activity(day.ActivityNotes, "Daytime travel"),
                day.DressCode ?? Formality.Unknown, Weather(day.Weather, evening: false)));
            if (day.EveningActivityNotes is not null)
                result.Add(new PlanSlot(day.Date, 1, Activity(day.EveningActivityNotes, "Evening travel"),
                    day.EveningDressCode ?? day.DressCode ?? Formality.Unknown, Weather(day.Weather, evening: true)));
        }
        return result;
    }

    public static void Validate(IReadOnlyList<PlanSlot> requested, IReadOnlyList<PlannedOutfit> outfits,
        IReadOnlyDictionary<Guid, ClothingCategory> eligible, bool allowReuse)
    {
        var missing = requested.Select(slot => (slot.Date, slot.SortOrder)).ToHashSet();
        var used = new HashSet<Guid>();
        if (requested.Count is < 1 or > MaxOutfits || requested.Count != missing.Count || outfits.Count != requested.Count)
            throw InvalidPlan();
        foreach (var outfit in outfits)
        {
            if (outfit.SortOrder is < 0 or > 1 || !missing.Remove((outfit.Date, outfit.SortOrder)) ||
                OutfitRules.Validate(outfit.Items, eligible) is not null)
                throw InvalidPlan();
            if (!allowReuse && outfit.Items.Any(item => !used.Add(item.ClothingItemId)))
                throw InvalidPlan();
        }
        if (missing.Count != 0) throw InvalidPlan();
    }

    public static IReadOnlyDictionary<Guid, DateOnly[]> UseDates(IEnumerable<PlannedOutfit> outfits) =>
        outfits.SelectMany(outfit => outfit.Items.Select(item => (item.ClothingItemId, outfit.Date)))
            .GroupBy(use => use.ClothingItemId)
            .ToDictionary(group => group.Key, group => group.Select(use => use.Date).Distinct().Order().ToArray());

    private static TripException InvalidPlan() => new(422, "invalid_trip_plan",
        "The proposal does not cover every scheduled outfit with eligible garments. The saved plan was kept.");

    private static string Activity(string? notes, string fallback) => string.IsNullOrWhiteSpace(notes)
        ? fallback : notes[..Math.Min(notes.Length, 500)];

    private static ManualWeather? Weather(TripWeather? weather, bool evening) => weather is null ? null :
        new ManualWeather(evening ? weather.LowC ?? weather.HighC : weather.HighC ?? weather.LowC, weather.Precipitation);
}

using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Styling;

public static class CandidateRanking
{
    public static IReadOnlyList<StyleCandidate> Select(IEnumerable<StyleCandidate> candidates, StylistContext context,
        StylistLimits limits, DateOnly today, Formality preferredFormality, IReadOnlyCollection<Colour> preferred,
        IReadOnlyCollection<Colour> disliked, Func<StyleCandidate, int>? priorityAdjustment = null)
    {
        var ordered = candidates.Where(item => OutfitRules.Slots.Any(slot => OutfitRules.Fits(item.Category, slot)))
            .OrderByDescending(item => Score(item, context, today, preferredFormality, preferred, disliked) +
                (priorityAdjustment?.Invoke(item) ?? 0))
            .ThenBy(item => item.Id).ToArray();
        var locked = context.Locks.Select(item => item.ClothingItemId).ToHashSet();
        var result = ordered.Where(item => locked.Contains(item.Id)).ToDictionary(item => item.Id);
        var pools = OutfitRules.Slots.Select(slot => ordered
            .Where(item => OutfitRules.Fits(item.Category, slot) && !locked.Contains(item.Id))
            .OrderByDescending(item => slot == OutfitSlot.Outerwear && context.Weather?.TemperatureC is <= 10 &&
                item.Warmth is Warmth.Medium or Warmth.Heavy)
            .Take(limits.CandidatesPerSlot).ToArray()).ToArray();

        // Keep coverage across slots before adding depth. Top and midlayer share the same pool.
        for (var rank = 0; rank < limits.CandidatesPerSlot; rank++)
        foreach (var pool in pools)
        {
            if (result.Count >= limits.CandidateLimit) return result.Values.ToArray();
            if (rank < pool.Length) result.TryAdd(pool[rank].Id, pool[rank]);
        }
        return result.Values.ToArray();
    }

    private static int Score(StyleCandidate item, StylistContext context, DateOnly today,
        Formality preferredFormality, IReadOnlyCollection<Colour> preferred, IReadOnlyCollection<Colour> disliked)
    {
        var score = context.DressCode switch
        {
            Formality.Unknown => preferredFormality != Formality.Unknown && item.Formality == preferredFormality ? 2 : 0,
            var target when item.Formality == target => 8,
            Formality.SmartCasual when item.Formality is Formality.Casual or Formality.Business => 3,
            _ => 0
        };
        var season = today.Month switch
        {
            12 or 1 or 2 => Season.Winter,
            >= 3 and <= 5 => Season.Spring,
            >= 6 and <= 8 => Season.Summer,
            _ => Season.Autumn
        };
        if (item.Seasons.Contains(season) || item.Seasons.Contains(Season.AllSeason)) score += 2;
        if (context.Weather?.TemperatureC is <= 10 && item.Warmth is Warmth.Medium or Warmth.Heavy) score += 3;
        if (context.Weather?.TemperatureC is >= 22 && item.Warmth == Warmth.Light) score += 3;
        if (preferred.Contains(item.Colour)) score += 2;
        if (disliked.Contains(item.Colour)) score -= 2;
        if (item.LastWorn is DateOnly date && date <= today && today.DayNumber - date.DayNumber <= 7) score -= 2;
        return score;
    }
}

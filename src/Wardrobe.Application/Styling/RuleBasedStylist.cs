using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Styling;

public static class RuleBasedStylist
{
    public static IReadOnlyList<ProviderOutfit> Propose(StylistProviderRequest request)
    {
        var locks = request.LockedItems;
        var lockedIds = locks.Select(item => item.ClothingItemId).ToHashSet();
        var candidates = request.Candidates.ToDictionary(item => item.Id);
        var order = request.Candidates.Select((item, index) => (item.Id, index))
            .ToDictionary(entry => entry.Id, entry => entry.index);
        var sets = new List<ProviderSelection[]>();
        AddBase([OutfitSlot.BaseTop, OutfitSlot.Bottom, OutfitSlot.Footwear], OutfitSlot.OnePiece);
        AddBase([OutfitSlot.OnePiece, OutfitSlot.Footwear], OutfitSlot.BaseTop, OutfitSlot.Bottom);

        // Deduplicate by garments rather than display order or interchangeable top/midlayer assignments.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return sets.OrderBy(items => items.Sum(item => order[item.ClothingItemId]) + ColourPenalty(items))
            .Where(items => seen.Add(string.Join(",", items.Select(item => item.ClothingItemId).Order())))
            .Take(request.Count)
            .Select((items, index) => new ProviderOutfit($"Wardrobe combination {index + 1}",
                OutfitRules.NeedsOuterwear(request.Weather) && items.Any(item => item.Slot == OutfitSlot.Outerwear)
                    ? "Pairs pieces from your wardrobe and includes an outer layer for the supplied conditions."
                    : "Combines compatible wardrobe pieces using the requested dress code and available garment details.",
                items.OrderBy(item => item.Slot).ToArray())).ToArray();

        void AddBase(OutfitSlot[] required, params OutfitSlot[] forbidden)
        {
            if (locks.Any(item => forbidden.Contains(item.Slot))) return;
            var open = required.Where(slot => locks.All(item => item.Slot != slot)).ToArray();
            Fill(open, 0, locks.ToList());
        }

        void Fill(OutfitSlot[] open, int index, List<ProviderSelection> selected)
        {
            if (index == open.Length)
            {
                var result = selected.ToList();
                if (OutfitRules.NeedsOuterwear(request.Weather) && result.All(item => item.Slot != OutfitSlot.Outerwear))
                {
                    var outer = request.Candidates.FirstOrDefault(item => item.Category == ClothingCategory.Outerwear &&
                        (request.Weather?.TemperatureC is not <= 10 || item.Warmth is Warmth.Medium or Warmth.Heavy));
                    if (outer is not null && result.Count < OutfitRules.MaxItems)
                        result.Add(new ProviderSelection(outer.Id, OutfitSlot.Outerwear));
                }
                if (result.Count <= OutfitRules.MaxItems) sets.Add(result.ToArray());
                return;
            }
            var slot = open[index];
            foreach (var item in request.Candidates)
            {
                if (lockedIds.Contains(item.Id) || !OutfitRules.Fits(item.Category, slot) ||
                    selected.Any(selection => selection.ClothingItemId == item.Id)) continue;
                selected.Add(new ProviderSelection(item.Id, slot));
                Fill(open, index + 1, selected);
                selected.RemoveAt(selected.Count - 1);
            }
        }

        int ColourPenalty(ProviderSelection[] items)
        {
            var distinct = items.Select(item => candidates[item.ClothingItemId].Colour)
                .Where(colour => colour is not (Colour.Black or Colour.White or Colour.Grey or Colour.Navy or
                    Colour.Beige or Colour.Cream or Colour.Unknown or Colour.Other)).Distinct().Count();
            return Math.Max(0, distinct - 1) * 2;
        }
    }
}

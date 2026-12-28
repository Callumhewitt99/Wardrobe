using System.Linq.Expressions;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Styling;

public static class OutfitRules
{
    public const int MaxItems = 10;

    public static IReadOnlyList<OutfitSlot> Slots { get; } = Array.AsReadOnly(Enum.GetValues<OutfitSlot>());

    public static Expression<Func<ClothingItem, bool>> Eligible { get; } = item =>
        item.ArchivedUtc == null && item.ReviewState == ReviewState.Ready && item.Availability == Availability.Available;

    public static bool Fits(ClothingCategory category, OutfitSlot slot) => (category, slot) switch
    {
        (ClothingCategory.Top, OutfitSlot.BaseTop or OutfitSlot.MidLayer) => true,
        (ClothingCategory.Bottom, OutfitSlot.Bottom) => true,
        (ClothingCategory.OnePiece, OutfitSlot.OnePiece) => true,
        (ClothingCategory.Outerwear, OutfitSlot.Outerwear) => true,
        (ClothingCategory.Footwear, OutfitSlot.Footwear) => true,
        (ClothingCategory.Accessory, OutfitSlot.Accessory) => true,
        _ => false
    };

    public static string? Validate(IReadOnlyList<OutfitSelection> items,
        IReadOnlyDictionary<Guid, ClothingCategory> eligible, bool requireComplete = true)
    {
        if (items.Count > MaxItems) return "Too many garments were selected.";
        var ids = new HashSet<Guid>();
        var slots = new HashSet<OutfitSlot>();
        foreach (var item in items)
        {
            if (item is null) return "Each selection must specify an item ID and slot.";
            if (!ids.Add(item.ClothingItemId)) return "An item may only appear once.";
            if (!slots.Add(item.Slot) && item.Slot != OutfitSlot.Accessory)
                return "Only accessories can share a slot.";
            if (!eligible.TryGetValue(item.ClothingItemId, out var category))
                return "Each selected garment must be owned, ready, available and active.";
            if (!Fits(category, item.Slot)) return "The garment category is incompatible with its slot.";
        }
        var onePiece = slots.Contains(OutfitSlot.OnePiece);
        var top = slots.Contains(OutfitSlot.BaseTop);
        var bottom = slots.Contains(OutfitSlot.Bottom);
        if (onePiece && (top || bottom)) return "Use a one-piece or a top and bottom.";
        if (requireComplete && (!slots.Contains(OutfitSlot.Footwear) || (!onePiece && !(top && bottom))))
            return "Add footwear and either a one-piece or both a top and a bottom.";
        return null;
    }

    public static bool NeedsOuterwear(ManualWeather? weather) =>
        weather is { TemperatureC: <= 10 } or { Precipitation: Precipitation.Rain or Precipitation.Snow or Precipitation.Mixed };

    public static void ValidateWeather(ManualWeather? weather)
    {
        if (weather is null) return;
        if (weather.TemperatureC is < -60 or > 60 || !Enum.IsDefined(weather.Precipitation) || weather.Source != "Manual")
            throw new OutfitSelectionException(400, "invalid_weather", "Use manual weather, supported precipitation and a temperature from -60 to 60 Celsius.");
    }

    public static string CombinationKey(IEnumerable<OutfitSelection> items) =>
        string.Join(",", items.Select(item => item.ClothingItemId).Order());
}

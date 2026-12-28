using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;

namespace Wardrobe.Infrastructure.Wardrobe;

internal static class ClothingMetadataEdits
{
    public static void Apply(ClothingItem item, ClothingPatch patch, bool approve)
    {
        if (!approve && !(patch.Name.Supplied || patch.Category.Supplied || patch.Subcategory.Supplied ||
            patch.Brand.Supplied || patch.SizeLabel.Supplied || patch.Material.Supplied ||
            patch.PrimaryColour.Supplied || patch.SecondaryColour.Supplied || patch.Formality.Supplied ||
            patch.Seasons.Supplied || patch.Warmth.Supplied || patch.Availability.Supplied ||
            patch.Notes.Supplied || patch.PurchasePriceMinor.Supplied || patch.CurrencyCode.Supplied))
            throw Invalid("Supply at least one editable metadata field.");

        if (patch.Name.Supplied)
            item.Name = Text(patch.Name.Value, 160) ?? throw Invalid("A name is required.");
        if (patch.Category.Supplied) item.Category = Controlled(patch.Category.Value);
        if (patch.Subcategory.Supplied) item.Subcategory = Text(patch.Subcategory.Value, 100);
        if (patch.Brand.Supplied) item.Brand = Text(patch.Brand.Value, 100);
        if (patch.SizeLabel.Supplied) item.SizeLabel = Text(patch.SizeLabel.Value, 50);
        if (patch.Material.Supplied) item.Material = Text(patch.Material.Value, 160);
        if (patch.PrimaryColour.Supplied) item.PrimaryColour = Controlled(patch.PrimaryColour.Value);
        if (patch.SecondaryColour.Supplied)
            item.SecondaryColour = patch.SecondaryColour.Value is null ? null : Controlled(patch.SecondaryColour.Value);
        if (patch.Formality.Supplied) item.Formality = Controlled(patch.Formality.Value);
        if (patch.Warmth.Supplied) item.Warmth = Controlled(patch.Warmth.Value);
        if (patch.Availability.Supplied) item.Availability = Controlled(patch.Availability.Value);
        if (patch.Notes.Supplied) item.Notes = Text(patch.Notes.Value, 2000);
        if (patch.Seasons.Supplied)
        {
            if (patch.Seasons.Value is not { Count: > 0 } seasons || seasons.Any(value => !Enum.IsDefined(value)))
                throw Invalid("Choose at least one supported season.");
            item.Seasons = seasons.Contains(Season.AllSeason) ? [Season.AllSeason] :
                seasons.Where(value => value != Season.Unknown || seasons.All(candidate => candidate == Season.Unknown))
                    .Distinct().Order().ToList();
        }
        if (patch.PurchasePriceMinor.Supplied) item.PurchasePriceMinor = patch.PurchasePriceMinor.Value;
        if (patch.CurrencyCode.Supplied) item.CurrencyCode = Text(patch.CurrencyCode.Value, 3)?.ToUpperInvariant();
        if (item.PurchasePriceMinor is < 0 ||
            (item.PurchasePriceMinor.HasValue != (item.CurrencyCode is not null)) ||
            (item.CurrencyCode is { } currency && (currency.Length != 3 || currency.Any(value => value is < 'A' or > 'Z'))))
            throw Invalid("Supply a nonnegative price and three-letter currency together, or clear both.");

        // This explicit owner save/approval is authoritative. Workers never edit these fields.
        item.ReviewState = ReviewState.Ready;
    }

    public static string? Text(string? value, int max)
    {
        var text = value?.Trim();
        if (text is { Length: > 0 } && (text.Length > max || text.Any(character => char.IsControl(character) && character is not '\r' and not '\n' and not '\t')))
            throw Invalid("A metadata field exceeds its limit or contains unsupported control characters.");
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static T Controlled<T>(T? value) where T : struct, Enum =>
        value is T choice && Enum.IsDefined(choice) ? choice : throw Invalid("Choose a supported controlled value.");

    private static WardrobeRequestException Invalid(string message) => new(400, "validation_failed", message);
}

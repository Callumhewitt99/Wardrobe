using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Styling;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Wardrobe;

namespace Wardrobe.Infrastructure.Styling;

internal static class OutfitViews
{
    public static async Task<Dictionary<Guid, GarmentView>> LoadAsync(WardrobeDbContext database,
        Guid[] ids, CancellationToken cancellationToken)
    {
        var garments = await database.ClothingItems.AsNoTracking().Where(item => ids.Contains(item.Id))
            .Select(item => new GarmentView(item.Id, item.Name, item.Category, item.PrimaryColour, item.Warmth,
                item.Availability, item.ReviewState, item.ArchivedUtc != null, database.ClothingImages
                    .Where(image => image.ItemId == item.Id &&
                        (image.Kind == ImageKind.Thumbnail || image.Kind == ImageKind.Original))
                    .OrderByDescending(image => image.Kind == ImageKind.Thumbnail)
                    .Select(image => (Guid?)image.Id).FirstOrDefault()))
            .ToListAsync(cancellationToken);
        return garments.ToDictionary(item => item.Id);
    }

    public static StyledGarment Garment(GarmentView garment, OutfitSelection selection) => new(garment.Id,
        selection.Slot, selection.IsLocked, garment.Name, garment.Category, garment.Colour, garment.Availability,
        garment.ReviewState, garment.Archived, garment.ImageId is Guid imageId ? ClothingCatalog.ImageUrl(imageId) : null);

    public static IReadOnlyList<string> Warnings(IEnumerable<StyledGarment> garments) =>
        garments.Any(item => item.IsArchived || item.Availability != Availability.Available || item.ReviewState != ReviewState.Ready)
            ? ["Some saved garments are archived, unavailable, or need review. Check the selection before reusing it."] : [];

    internal sealed record GarmentView(Guid Id, string Name, ClothingCategory Category, Colour Colour, Warmth Warmth,
        Availability Availability, ReviewState ReviewState, bool Archived, Guid? ImageId)
    {
        public bool Eligible => !Archived && Availability == Availability.Available && ReviewState == ReviewState.Ready;
    }
}

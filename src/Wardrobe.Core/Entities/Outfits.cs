namespace Wardrobe.Core.Entities;

public sealed class Outfit : IOwnedEntity, IVersionedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public required string Name { get; set; }
    public required string Occasion { get; set; }
    public Formality? DressCode { get; set; }
    public string? WeatherContextJson { get; set; }
    public string? Notes { get; set; }
    public required string Explanation { get; set; }
    public OutfitSource Source { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class OutfitItem : IOwnedEntity
{
    public Guid OwnerId { get; set; }
    public Guid OutfitId { get; set; }
    public Guid ClothingItemId { get; set; }
    public OutfitSlot Slot { get; set; }
    public int SortOrder { get; set; }
    public bool IsLocked { get; set; }
}

public sealed class WearEvent : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid? OutfitId { get; set; }
    public DateOnly WornDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class WearEventItem : IOwnedEntity
{
    public Guid OwnerId { get; set; }
    public Guid WearEventId { get; set; }
    public Guid ClothingItemId { get; set; }
}

namespace Wardrobe.Core.Entities;

public sealed class Trip : IOwnedEntity, IVersionedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public required string Title { get; set; }
    public required string Destination { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? TimeZoneId { get; set; }
    public string? PreferencesJson { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class TripDay : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid TripId { get; set; }
    public DateOnly Date { get; set; }
    public string ActivityNotes { get; set; } = "";
    public string? ManualWeatherJson { get; set; }
}

public sealed class TripDayOutfit : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid TripDayId { get; set; }
    public required string Label { get; set; }
    public required string Explanation { get; set; }
    public int SortOrder { get; set; }
}

public sealed class TripDayOutfitItem : IOwnedEntity
{
    public Guid OwnerId { get; set; }
    public Guid TripDayOutfitId { get; set; }
    public Guid ClothingItemId { get; set; }
    public OutfitSlot Slot { get; set; }
}

public sealed class PackingEntry : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid TripId { get; set; }
    public Guid? ClothingItemId { get; set; }
    public string? ManualLabel { get; set; }
    public int Quantity { get; set; } = 1;
    public bool IsPacked { get; set; }
    public PackingSource Source { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

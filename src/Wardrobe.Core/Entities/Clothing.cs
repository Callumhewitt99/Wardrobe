namespace Wardrobe.Core.Entities;

public sealed class ClothingItem : IOwnedEntity, IVersionedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public required string Name { get; set; }
    public ClothingCategory Category { get; set; } = ClothingCategory.Other;
    public string? Subcategory { get; set; }
    public string? Brand { get; set; }
    public string? SizeLabel { get; set; }
    public string? Material { get; set; }
    public Colour PrimaryColour { get; set; } = Colour.Unknown;
    public Colour? SecondaryColour { get; set; }
    public Formality Formality { get; set; } = Formality.Unknown;
    public List<Season> Seasons { get; set; } = [Season.Unknown];
    public Warmth Warmth { get; set; } = Warmth.Unknown;
    public Availability Availability { get; set; } = Availability.Available;
    public bool IsFavourite { get; set; }
    public ReviewState ReviewState { get; set; } = ReviewState.Draft;
    public string? Notes { get; set; }
    public long? PurchasePriceMinor { get; set; }
    public string? CurrencyCode { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public DateTime? ArchivedUtc { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class ClothingImage : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid ItemId { get; set; }
    public ImageKind Kind { get; set; }
    public required string StorageKey { get; set; }
    public required string MimeType { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public long ByteCount { get; set; }
    public required string Sha256 { get; set; }
    public DateTime CreatedUtc { get; set; }
    public bool IsPrimary { get; set; }
}

public sealed class ProcessingJob : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid ItemId { get; set; }
    public ProcessingOperation Operation { get; set; }
    public ProcessingStatus Status { get; set; } = ProcessingStatus.Pending;
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 3;
    public DateTime NextAttemptUtc { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public Guid? LeaseToken { get; set; }
    public string? ErrorCode { get; set; }
    public string? SafeErrorMessage { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public DateTime? CompletedUtc { get; set; }
}

public sealed class ClothingSuggestion : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid ItemId { get; set; }
    public Guid JobId { get; set; }
    public Guid GenerationId { get; set; }
    public long BaseItemVersion { get; set; }
    public SuggestionReviewStatus ReviewStatus { get; set; } = SuggestionReviewStatus.Pending;
    public required string Source { get; set; }
    public int SchemaVersion { get; set; } = 1;
    public required string SuggestedFieldsJson { get; set; }
    public string? ConfidenceJson { get; set; }
    public string? ProviderName { get; set; }
    public string? ModelId { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ReviewedUtc { get; set; }
}

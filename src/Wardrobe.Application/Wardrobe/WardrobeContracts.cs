using Wardrobe.Application.Contracts;
using Wardrobe.Application.Recognition;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Wardrobe;

public sealed record ClothingQuery(
    string? Search = null, ClothingCategory? Category = null, Colour? Colour = null,
    Formality? Formality = null, Season? Season = null, Availability? Availability = null,
    ReviewState? ReviewState = null, bool IncludeArchived = false, int Page = 1, int PageSize = 24, bool FavouritesOnly = false);

public readonly record struct FieldChange<T>(bool Supplied, T Value);

public sealed record ClothingPatch
{
    public long ExpectedVersion { get; init; }
    public FieldChange<string?> Name { get; init; }
    public FieldChange<ClothingCategory?> Category { get; init; }
    public FieldChange<string?> Subcategory { get; init; }
    public FieldChange<string?> Brand { get; init; }
    public FieldChange<string?> SizeLabel { get; init; }
    public FieldChange<string?> Material { get; init; }
    public FieldChange<Colour?> PrimaryColour { get; init; }
    public FieldChange<Colour?> SecondaryColour { get; init; }
    public FieldChange<Formality?> Formality { get; init; }
    public FieldChange<List<Season>?> Seasons { get; init; }
    public FieldChange<Warmth?> Warmth { get; init; }
    public FieldChange<Availability?> Availability { get; init; }
    public FieldChange<string?> Notes { get; init; }
    public FieldChange<long?> PurchasePriceMinor { get; init; }
    public FieldChange<string?> CurrencyCode { get; init; }
}

public sealed record ClothingSummary(
    Guid Id, string Name, ClothingCategory Category, Colour PrimaryColour, Formality Formality,
    Availability Availability, ReviewState ReviewState, string? ThumbnailUrl, long Version, bool IsFavourite);

public sealed record ImageSummary(Guid Id, ImageKind Kind, string Url, string MimeType, int Width, int Height, long ByteCount);
public sealed record JobSummary(Guid Id, ProcessingOperation Operation, ProcessingStatus Status, int AttemptCount,
    int MaxAttempts, DateTime NextAttemptUtc, string? ErrorCode, string? SafeErrorMessage, DateTime? CompletedUtc);
public sealed record ClothingDetail(
    Guid Id, string Name, ClothingCategory Category, string? Subcategory, string? Brand,
    string? SizeLabel, string? Material, Colour PrimaryColour, Colour? SecondaryColour,
    Formality Formality, IReadOnlyList<Season> Seasons, Warmth Warmth, Availability Availability,
    ReviewState ReviewState, string? Notes, long? PurchasePriceMinor, string? CurrencyCode,
    DateTime CreatedUtc, DateTime UpdatedUtc, DateTime? ArchivedUtc, long Version,
    IReadOnlyList<ImageSummary> Images, IReadOnlyList<JobSummary> Jobs,
    IReadOnlyList<ClothingSuggestionSummary> Suggestions, bool IsFavourite);
public sealed record UploadContent(Stream Content, Guid IdempotencyKey, string? Name);
public sealed record ImageContent(Stream Content, string MimeType);

public interface IClothingCatalog
{
    Task<PagedResponse<ClothingSummary>> ListAsync(ClothingQuery query, CancellationToken cancellationToken);
    Task<ClothingDetail> GetAsync(Guid itemId, CancellationToken cancellationToken);
    Task<ClothingDetail> EditAsync(Guid itemId, ClothingPatch patch, bool approve, CancellationToken cancellationToken);
    Task<ClothingDetail> SetArchivedAsync(Guid itemId, long expectedVersion, bool archived, CancellationToken cancellationToken);
    Task<ClothingDetail> SetFavouriteAsync(Guid itemId, FavouriteUpdate request, CancellationToken cancellationToken);
    Task SetLaundryAsync(LaundryUpdate request, CancellationToken cancellationToken);
    Task<IReadOnlyList<JobSummary>> JobsAsync(Guid itemId, CancellationToken cancellationToken);
    Task<JobSummary> RetryAsync(Guid itemId, ProcessingOperation operation, CancellationToken cancellationToken);
    Task<ImageContent> OpenImageAsync(Guid imageId, CancellationToken cancellationToken);
}

public interface IClothingUpload
{
    Task<ClothingDetail> UploadAsync(UploadContent upload, CancellationToken cancellationToken);
}

public sealed class WardrobeRequestException(int statusCode, string code, string safeMessage) : Exception(safeMessage)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
}

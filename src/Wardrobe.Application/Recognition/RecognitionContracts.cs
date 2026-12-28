using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Recognition;

public sealed record ClothingSuggestionFields(
    int SchemaVersion, string Name, ClothingCategory Category, string? Subcategory, string? Brand,
    string? SizeLabel, Colour PrimaryColour, Colour? SecondaryColour, string? Material,
    Formality Formality, IReadOnlyList<Season> Seasons, Warmth Warmth, string? Notes,
    IReadOnlyList<string> UncertainFields);

public sealed record GarmentImageInput(byte[] Bytes, string MimeType);
public sealed record VisionUsage(long? InputTokens = null, long? OutputTokens = null);
public sealed record VisionProposal(string Json, VisionUsage Usage);
public sealed record VisionProviderStatus(
    string Mode, string Provider, string? ModelId, bool IsAvailable, bool SendsPhotos,
    string? UnavailableCode, string? SafeMessage);

public interface IClothingVisionProvider
{
    VisionProviderStatus Status { get; }
    Task<VisionProposal> AnalyseAsync(GarmentImageInput image, CancellationToken cancellationToken);
}

public sealed class VisionProviderException(string code, string safeMessage, bool retryable = false,
    TimeSpan? retryAfter = null) : Exception(safeMessage)
{
    public string Code { get; } = code;
    public bool Retryable { get; } = retryable;
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

public sealed record ClothingSuggestionSummary(
    Guid Id, string Source, string? ProviderName, string? ModelId, int SchemaVersion,
    ClothingSuggestionFields Fields, SuggestionReviewStatus ReviewStatus,
    long BaseItemVersion, bool IsStale, bool IsFake, DateTime CreatedUtc, DateTime? ReviewedUtc);

public interface IClothingRecognition
{
    VisionProviderStatus Status { get; }
    Task<IReadOnlyList<ClothingSuggestionSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken);
    Task<ClothingDetail> ReviewAsync(Guid itemId, Guid suggestionId, ClothingPatch patch,
        bool discard, CancellationToken cancellationToken);
}

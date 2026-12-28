using System.Text.Json.Serialization;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Styling;

public enum Precipitation { Unknown, None, Rain, Snow, Mixed }
public enum StylistSource { RuleBased, Fake, AI }

public sealed record ManualWeather(decimal? TemperatureC, Precipitation Precipitation = Precipitation.Unknown,
    string Source = "Manual");

public sealed record OutfitSelection([property: JsonRequired] Guid ClothingItemId,
    [property: JsonRequired] OutfitSlot Slot, bool IsLocked = false);

public sealed record GenerateOutfitsRequest(string Occasion, Formality? DressCode = null, ManualWeather? Weather = null,
    IReadOnlyList<OutfitSelection>? LockedItems = null, IReadOnlyList<Guid>? ExcludedItemIds = null, int Count = 1);

public sealed record StylistContext(string Occasion, Formality DressCode, ManualWeather? Weather,
    IReadOnlyList<OutfitSelection> Locks, int Count);

public sealed record StyleCandidate(Guid Id, string Name, ClothingCategory Category, Colour Colour, Formality Formality,
    Warmth Warmth, IReadOnlyList<Season> Seasons, DateOnly? LastWorn);

public sealed record ProviderCandidate(Guid Id, string Name, ClothingCategory Category, Colour Colour, Formality Formality,
    Warmth Warmth);

public sealed record ProviderSelection(Guid ClothingItemId, OutfitSlot Slot);
public sealed record ProviderOutfit(string Title, string Explanation, IReadOnlyList<ProviderSelection> Items);
public sealed record ProviderBatch(int SchemaVersion, IReadOnlyList<ProviderOutfit> Suggestions, IReadOnlyList<string> Warnings);
public sealed record StylistProviderRequest(string Occasion, Formality DressCode, ManualWeather? Weather, int Count,
    IReadOnlyList<ProviderSelection> LockedItems, IReadOnlyList<ProviderCandidate> Candidates, string? Correction,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<Guid>? PreferredItemIds = null);
public sealed record StylistProviderStatus(StylistSource Source, bool IsAvailable, string? UnavailableReason);

public interface IStylistProvider
{
    StylistProviderStatus Status { get; }
    Task<string> ProposeAsync(StylistProviderRequest request, CancellationToken cancellationToken);
}

public sealed record StyledGarment(Guid ClothingItemId, OutfitSlot Slot, bool IsLocked, string Name, ClothingCategory Category,
    Colour PrimaryColour, Availability Availability, ReviewState ReviewState, bool IsArchived, string? ImageUrl);
public sealed record OutfitSuggestion(string Title, string Explanation, IReadOnlyList<StyledGarment> Items);
public sealed record OutfitGeneration(StylistSource Source, IReadOnlyList<OutfitSuggestion> Suggestions, IReadOnlyList<string> Warnings);

public interface IStylist
{
    Task<OutfitGeneration> GenerateAsync(GenerateOutfitsRequest request, CancellationToken cancellationToken);
}

public sealed record StylistLimits(int CandidatesPerSlot, int CandidateLimit);

public sealed class OutfitSelectionException(int statusCode, string code, string message,
    IReadOnlyList<string>? missingCategories = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public IReadOnlyList<string> MissingCategories { get; } = missingCategories ?? [];
}

public sealed class StylistProviderException(string code, bool canRepair = false) : Exception("The stylist provider could not return a usable proposal.")
{
    public string Code { get; } = code;
    public bool CanRepair { get; } = canRepair;
}

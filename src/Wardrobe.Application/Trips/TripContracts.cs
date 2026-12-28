using Wardrobe.Application.Contracts;
using Wardrobe.Application.Styling;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Trips;

public sealed record TripPreferences(bool AllowClothingReuse = true, int? MaxDistinctClothingItems = null,
    bool HasLaundryAccess = false);

public sealed record TripWeather(decimal? LowC = null, decimal? HighC = null,
    Precipitation Precipitation = Precipitation.Unknown);

public sealed record TripDayInput(DateOnly Date, string? ActivityNotes = null, Formality? DressCode = null,
    TripWeather? Weather = null, string? EveningActivityNotes = null, Formality? EveningDressCode = null);

public sealed record CreateTripRequest(string Title, string Destination, DateOnly StartDate, DateOnly EndDate,
    string? TimeZoneId = null, TripPreferences? Preferences = null, IReadOnlyList<TripDayInput>? Days = null);

public sealed class EditTripRequest
{
    private string? timeZoneId;
    public long ExpectedVersion { get; init; }
    public string? Title { get; init; }
    public string? Destination { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? TimeZoneId { get => timeZoneId; init { timeZoneId = value; IncludesTimeZone = true; } }
    internal bool IncludesTimeZone { get; private set; }
    public TripPreferences? Preferences { get; init; }
    public IReadOnlyList<TripDayInput>? Days { get; init; }
    public bool ConfirmRemovePlannedDays { get; init; }
}

public sealed record AddPackingRequest(long ExpectedVersion, string Label, int Quantity = 1);
public sealed record GenerateTripRequest(long ExpectedVersion, Guid? WeatherContextId = null);
public sealed record EditPackingRequest(long ExpectedVersion, bool? IsPacked = null, string? Label = null,
    int? Quantity = null);

public sealed record TripSummary(Guid Id, string Title, string Destination, DateOnly StartDate, DateOnly EndDate,
    string? TimeZoneId, long Version);

public sealed record TripDayOutfitDetail(Guid Id, string Label, string Explanation, int SortOrder,
    IReadOnlyList<StyledGarment> Items);

public sealed record TripDayDetail(Guid Id, DateOnly Date, string ActivityNotes, Formality? DressCode,
    TripWeather? Weather, string? EveningActivityNotes, Formality? EveningDressCode, IReadOnlyList<TripDayOutfitDetail> Outfits);

public sealed record PackingDetail(Guid Id, PackingSource Source, Guid? ClothingItemId, string Label,
    int Quantity, bool IsPacked, IReadOnlyList<DateOnly> UseDates, bool IsUnavailable, string? ImageUrl);

public sealed record TripPlanInfo(DateTime GeneratedUtc, StylistSource? ProviderSource, int ProviderOutfits, int LocalOutfits,
    bool NeedsRegeneration, IReadOnlyList<string> Warnings);

public sealed record TripDetail(Guid Id, string Title, string Destination, DateOnly StartDate, DateOnly EndDate,
    string? TimeZoneId, TripPreferences Preferences, IReadOnlyList<TripDayDetail> Days, IReadOnlyList<PackingDetail> Packing,
    TripPlanInfo? Plan, IReadOnlyList<string> Warnings, long Version, DateTime CreatedUtc, DateTime UpdatedUtc);

public interface ITripCatalog
{
    Task<PagedResponse<TripSummary>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<TripDetail> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<TripDetail> CreateAsync(CreateTripRequest request, CancellationToken cancellationToken);
    Task<TripDetail> EditAsync(Guid id, EditTripRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken);
    Task<TripDetail> AddPackingAsync(Guid id, AddPackingRequest request, CancellationToken cancellationToken);
    Task<TripDetail> EditPackingAsync(Guid id, Guid entryId, EditPackingRequest request, CancellationToken cancellationToken);
    Task<TripDetail> RemovePackingAsync(Guid id, Guid entryId, long expectedVersion, CancellationToken cancellationToken);
}

public interface ITripGeneration
{
    Task<TripDetail> GenerateAsync(Guid id, GenerateTripRequest request, CancellationToken cancellationToken);
}

public sealed class TripException(int status, string code, string message, IReadOnlyList<DateOnly>? dates = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public IReadOnlyList<DateOnly> Dates { get; } = dates ?? [];
}

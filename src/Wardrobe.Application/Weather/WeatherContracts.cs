using Wardrobe.Application.Providers;
using Wardrobe.Application.Trips;

namespace Wardrobe.Application.Weather;

public enum WeatherCoverage { Manual, Unavailable, NoMatch, Ambiguous, OutsideCoverage, Partial, Covered }

public sealed record WeatherOptions(WeatherMode Mode, bool AllowLookup, TimeSpan CacheDuration)
{
    public bool IsEnabled => Mode == WeatherMode.Fake || Mode == WeatherMode.OpenMeteo && AllowLookup;
}

public sealed record WeatherStatus(WeatherMode ConfiguredMode, WeatherMode ActiveMode, bool HostConsent);
public sealed record WeatherLocation(long Id, string Name, string? Region, string? Country);
public sealed record ForecastDay(DateOnly Date, TripWeather? Weather);
public sealed record WeatherContext(WeatherCoverage Coverage, string? Source, DateTimeOffset? RetrievedUtc,
    DateTimeOffset? ExpiresUtc, Guid? ContextId, WeatherLocation? Location, IReadOnlyList<WeatherLocation> Alternatives,
    IReadOnlyList<ForecastDay> Days);

public interface IWeatherContext
{
    WeatherStatus Status { get; }

    Task<WeatherContext> GetAsync(string? location, DateOnly start, DateOnly end, long? placeId, bool refresh,
        CancellationToken cancellationToken);

    WeatherContext? FindForTrip(Guid contextId, string location, DateOnly start, DateOnly end, Guid ownerId);
}

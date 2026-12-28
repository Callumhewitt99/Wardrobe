using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Application.Weather;

namespace Wardrobe.Infrastructure.Weather;

public sealed class WeatherCache : IDisposable
{
    internal MemoryCache Entries { get; } = new(new MemoryCacheOptions { SizeLimit = 256 });
    internal SemaphoreSlim Retrieval { get; } = new(1, 1);

    public void Dispose()
    {
        Entries.Dispose();
        Retrieval.Dispose();
    }
}

public sealed class WeatherContextService(WeatherOptions options, WeatherCache cache, OpenMeteo provider,
    ICurrentOwner currentOwner, TimeProvider clock) : IWeatherContext
{
    public WeatherStatus Status => new(options.Mode, options.IsEnabled ? options.Mode : WeatherMode.Manual, options.AllowLookup);

    public async Task<WeatherContext> GetAsync(string? location, DateOnly start, DateOnly end, long? placeId,
        bool refresh, CancellationToken cancellationToken)
    {
        var ownerId = currentOwner.OwnerId ?? throw new WardrobeRequestException(401, "authentication_required", "Sign in to continue.");
        var dates = TripPlanRules.Dates(start, end);
        var query = Normalize(location, placeId);
        if (!options.IsEnabled) return Empty(WeatherCoverage.Manual, dates);
        if (!await cache.Retrieval.WaitAsync(0, cancellationToken)) return Empty(WeatherCoverage.Unavailable, dates);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        try
        {
            var fake = options.Mode == WeatherMode.Fake;
            var source = fake ? "Development fake" : "Open-Meteo";
            var key = new SearchKey(ownerId, query);
            if (refresh || !cache.Entries.TryGetValue(key, out WeatherPlace[]? places) || places is null)
            {
                places = fake ? FakePlaces(query) : await provider.SearchAsync(query, token);
                cache.Entries.Set(key, places, Policy(options.CacheDuration));
            }
            if (places.Length == 0) return Empty(WeatherCoverage.NoMatch, dates) with { Source = source };

            var selected = placeId is long id ? places.SingleOrDefault(place => place.Location.Id == id) :
                places.Length == 1 ? places[0] : null;
            if (selected is null)
                return Empty(WeatherCoverage.Ambiguous, dates) with
                {
                    Source = source, Alternatives = places.Select(place => place.Location).ToArray()
                };

            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(),
                TimeZoneInfo.FindSystemTimeZoneById(selected.TimeZoneId)).DateTime);
            var coverageEnd = today.AddDays((fake ? 7 : OpenMeteo.ForecastDays) - 1);
            if (end < today || start > coverageEnd)
                return Empty(WeatherCoverage.OutsideCoverage, dates) with { Source = source, Location = selected.Location };

            var first = start < today ? today : start;
            var last = end > coverageEnd ? coverageEnd : end;
            var forecastKey = new ForecastKey(ownerId, selected, first, last);
            if (refresh || !cache.Entries.TryGetValue(forecastKey, out ForecastSnapshot? snapshot) || snapshot is null ||
                snapshot.ExpiresUtc <= clock.GetUtcNow())
            {
                var weather = fake ? FakeForecast(today) : await provider.ForecastAsync(selected, first, last, token);
                var retrieved = clock.GetUtcNow();
                snapshot = new ForecastSnapshot(retrieved, retrieved + options.CacheDuration, weather);
                cache.Entries.Set(forecastKey, snapshot, Policy(options.CacheDuration));
            }
            var days = dates.Select(date => new ForecastDay(date, date >= today && date <= coverageEnd
                ? snapshot.Days.GetValueOrDefault(date) : null)).ToArray();
            var known = days.Count(day => day.Weather is not null);
            var coverage = known == 0 ? WeatherCoverage.OutsideCoverage :
                known == days.Length ? WeatherCoverage.Covered : WeatherCoverage.Partial;
            Guid? contextId = known == 0 ? null : Guid.NewGuid();
            var context = new WeatherContext(coverage, source, snapshot.RetrievedUtc, snapshot.ExpiresUtc,
                contextId, selected.Location, [], days);
            if (contextId is Guid idForPlan)
                cache.Entries.Set(idForPlan, new PlanContext(ownerId, query, start, end, context),
                    Policy(snapshot.ExpiresUtc - clock.GetUtcNow()));
            return context;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Empty(WeatherCoverage.Unavailable, dates);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or
            InvalidTimeZoneException or TimeZoneNotFoundException)
        {
            return Empty(WeatherCoverage.Unavailable, dates);
        }
        finally { cache.Retrieval.Release(); }
    }

    public WeatherContext? FindForTrip(Guid contextId, string location, DateOnly start, DateOnly end, Guid ownerId) =>
        options.IsEnabled && cache.Entries.TryGetValue(contextId, out PlanContext? plan) && plan is not null &&
        plan.OwnerId == ownerId && plan.Start == start && plan.End == end &&
        string.Equals(plan.Location, location.Trim(), StringComparison.Ordinal) && plan.Context.ExpiresUtc > clock.GetUtcNow()
            ? plan.Context : null;

    private static string Normalize(string? location, long? placeId)
    {
        var query = location?.Trim();
        if (query is not { Length: >= 2 and <= 160 } || query.Any(char.IsControl) || placeId is <= 0)
            throw new WardrobeRequestException(400, "invalid_weather_location", "Enter a city or destination of 2–160 characters.");
        return query;
    }

    private static WeatherContext Empty(WeatherCoverage coverage, IEnumerable<DateOnly> dates) =>
        new(coverage, null, null, null, null, null, [], dates.Select(date => new ForecastDay(date, null)).ToArray());

    private static MemoryCacheEntryOptions Policy(TimeSpan duration) => new()
    {
        Size = 1, AbsoluteExpirationRelativeToNow = duration > TimeSpan.Zero ? duration : TimeSpan.FromTicks(1)
    };

    private static WeatherPlace[] FakePlaces(string query)
    {
        if (query.Equals("missing", StringComparison.OrdinalIgnoreCase)) return [];
        var first = new WeatherPlace(new WeatherLocation(1, query, "Fixture region", null), 0, 0, "UTC");
        return query.Equals("ambiguous", StringComparison.OrdinalIgnoreCase)
            ? [first, new WeatherPlace(new WeatherLocation(2, query, "Second fixture region", null), 0, 0, "UTC")]
            : [first];
    }

    private static IReadOnlyDictionary<DateOnly, TripWeather> FakeForecast(DateOnly today) =>
        Enumerable.Range(0, 7).ToDictionary(today.AddDays, day =>
            new TripWeather(6 + day, 13 + day, day % 2 == 0 ? Precipitation.Rain : Precipitation.None));

    private sealed record SearchKey(Guid OwnerId, string Query);
    private sealed record ForecastKey(Guid OwnerId, WeatherPlace Place, DateOnly Start, DateOnly End);
    private sealed record ForecastSnapshot(DateTimeOffset RetrievedUtc, DateTimeOffset ExpiresUtc,
        IReadOnlyDictionary<DateOnly, TripWeather> Days);
    private sealed record PlanContext(Guid OwnerId, string Location, DateOnly Start, DateOnly End, WeatherContext Context);
}

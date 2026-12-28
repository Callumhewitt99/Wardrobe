using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Application.Weather;

namespace Wardrobe.Infrastructure.Weather;

internal sealed record WeatherPlace(WeatherLocation Location, decimal Latitude, decimal Longitude, string TimeZoneId);

public sealed class OpenMeteo(HttpClient http)
{
    private const string Geocoding = "https://geocoding-api.open-meteo.com/v1/search";
    private const string Forecast = "https://api.open-meteo.com/v1/forecast";
    internal const int ForecastDays = 16;

    internal async Task<WeatherPlace[]> SearchAsync(string location, CancellationToken cancellationToken)
    {
        var wire = await ReadAsync<GeoResponse>(Geocoding + "?count=8&language=en&format=json&name=" +
            Uri.EscapeDataString(location), cancellationToken);
        return (wire.Results ?? []).Take(8)
            .Where(place => place is { Id: > 0, Name.Length: > 0 and <= 100, Latitude: >= -90 and <= 90,
                Longitude: >= -180 and <= 180, Timezone.Length: > 0 and <= 100 })
            .DistinctBy(place => place.Id)
            .Select(place => new WeatherPlace(new WeatherLocation(place.Id, place.Name!,
                ShortText(place.Admin1), ShortText(place.Country)), place.Latitude!.Value, place.Longitude!.Value,
                place.Timezone!)).ToArray();
    }

    internal async Task<IReadOnlyDictionary<DateOnly, TripWeather>> ForecastAsync(WeatherPlace place,
        DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        var uri = FormattableString.Invariant(
            $"{Forecast}?latitude={place.Latitude:F4}&longitude={place.Longitude:F4}&start_date={start:yyyy-MM-dd}&end_date={end:yyyy-MM-dd}") +
            "&temperature_unit=celsius" +
            "&daily=temperature_2m_min,temperature_2m_max,weather_code&timezone=" + Uri.EscapeDataString(place.TimeZoneId);
        var response = await ReadAsync<ForecastResponse>(uri, cancellationToken);
        if (response.Units is not { Low: "°C", High: "°C" } ||
            response.Daily is not { Time: { Length: > 0 and <= ForecastDays } dates, Low: { } low, High: { } high, Code: { } codes } ||
            low.Length != dates.Length || high.Length != dates.Length || codes.Length != dates.Length)
            throw new JsonException("Invalid daily weather fields.");
        var days = new Dictionary<DateOnly, TripWeather>();
        var seen = new HashSet<DateOnly>();
        for (var index = 0; index < dates.Length; index++)
        {
            if (!DateOnly.TryParseExact(dates[index], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                date < start || date > end || !seen.Add(date))
                throw new JsonException("Invalid or duplicated forecast date.");

            var minimum = Temperature(low[index]);
            var maximum = Temperature(high[index]);
            if (minimum > maximum) (minimum, maximum) = (null, null);
            var precipitation = codes[index] switch
            {
                0 or 1 or 2 or 3 or 45 or 48 => Precipitation.None,
                51 or 53 or 55 or 61 or 63 or 65 or 80 or 81 or 82 or 95 or 96 or 99 => Precipitation.Rain,
                71 or 73 or 75 or 77 or 85 or 86 => Precipitation.Snow,
                56 or 57 or 66 or 67 => Precipitation.Mixed,
                _ => Precipitation.Unknown
            };
            if (minimum is not null || maximum is not null || precipitation != Precipitation.Unknown)
                days.Add(date, new TripWeather(minimum, maximum, precipitation));
        }
        return days;
    }

    private async Task<T> ReadAsync<T>(string uri, CancellationToken cancellationToken) where T : class
    {
        using var response = await http.GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new JsonException("Weather response was empty.");
    }

    private static decimal? Temperature(decimal? value) => value is >= -60 and <= 60 ? value : null;
    private static string? ShortText(string? value) => value is { Length: > 0 and <= 100 } ? value : null;

    private sealed record GeoResponse(GeoPlace[]? Results);
    private sealed record GeoPlace(long Id, string? Name, string? Admin1, string? Country, decimal? Latitude,
        decimal? Longitude, string? Timezone);
    private sealed record ForecastResponse([property: JsonPropertyName("daily_units")] ForecastUnits? Units, ForecastSeries? Daily);
    private sealed record ForecastUnits([property: JsonPropertyName("temperature_2m_min")] string? Low,
        [property: JsonPropertyName("temperature_2m_max")] string? High);
    private sealed record ForecastSeries(string[]? Time, [property: JsonPropertyName("temperature_2m_min")] decimal?[]? Low,
        [property: JsonPropertyName("temperature_2m_max")] decimal?[]? High,
        [property: JsonPropertyName("weather_code")] int?[]? Code);
}

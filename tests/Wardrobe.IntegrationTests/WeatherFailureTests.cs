using System.Net;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Security;
using Wardrobe.Application.Weather;
using Wardrobe.Infrastructure.Weather;
using Xunit;

namespace Wardrobe.IntegrationTests;

public sealed class WeatherFailureTests
{
    [Fact]
    public async Task T15_Partial_forecast_keeps_missing_dates_unknown_and_context_owner_scoped()
    {
        var token = TestContext.Current.CancellationToken;
        using var transport = new UnavailableWeatherTransport();
        using var http = new HttpClient(transport, disposeHandler: false);
        using var cache = new WeatherCache();
        var ownerId = Guid.NewGuid();
        var clock = new FixtureClock(new DateTimeOffset(2032, 3, 27, 12, 0, 0, TimeSpan.Zero));
        var weather = new WeatherContextService(new WeatherOptions(WeatherMode.Fake, false, TimeSpan.FromMinutes(10)),
            cache, new OpenMeteo(http), new FixtureOwner(ownerId), clock);
        var start = new DateOnly(2032, 3, 26);
        var end = start.AddDays(2);

        var result = await weather.GetAsync("Fixture city", start, end, null, false, token);
        Assert.Equal(0, transport.RequestCount);
        Assert.Equal(WeatherCoverage.Partial, result.Coverage);
        Assert.Collection(result.Days,
            day => { Assert.Equal(start, day.Date); Assert.Null(day.Weather); },
            day => { Assert.Equal(start.AddDays(1), day.Date); Assert.NotNull(day.Weather); },
            day => { Assert.Equal(end, day.Date); Assert.NotNull(day.Weather); });
        var contextId = Assert.IsType<Guid>(result.ContextId);
        Assert.Equal(result, weather.FindForTrip(contextId, "Fixture city", start, end, ownerId));
        Assert.Null(weather.FindForTrip(contextId, "Fixture city", start, end, Guid.NewGuid()));
        Assert.Null(weather.FindForTrip(contextId, "Fixture city", start, end.AddDays(1), ownerId));
    }

    [Fact]
    public async Task T15_Transport_failure_returns_unknown_days_without_a_plan_context()
    {
        var token = TestContext.Current.CancellationToken;
        using var handler = new UnavailableWeatherTransport();
        using var http = new HttpClient(handler, disposeHandler: false);
        using var cache = new WeatherCache();
        var owner = new FixtureOwner(Guid.NewGuid());
        var options = new WeatherOptions(WeatherMode.OpenMeteo, true, TimeSpan.FromMinutes(10));
        var weather = new WeatherContextService(options, cache, new OpenMeteo(http), owner, TimeProvider.System);
        var start = new DateOnly(2032, 3, 27);

        var result = await weather.GetAsync("Fixture city", start, start.AddDays(1), null, false, token);
        Assert.Equal(1, handler.RequestCount);
        Assert.Equal(WeatherCoverage.Unavailable, result.Coverage);
        Assert.Null(result.ContextId);
        Assert.Null(result.Location);
        Assert.Equal(new[] { start, start.AddDays(1) }, result.Days.Select(day => day.Date));
        Assert.All(result.Days, day => Assert.Null(day.Weather));
    }

    private sealed record FixtureOwner(Guid? OwnerId) : ICurrentOwner;

    private sealed class FixtureClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class UnavailableWeatherTransport : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}

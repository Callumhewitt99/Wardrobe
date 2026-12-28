using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wardrobe.Application.Weather;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/weather")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WeatherController(IWeatherContext weather) : ControllerBase
{
    [HttpGet("status")]
    public WeatherStatus Status() => weather.Status;

    [HttpGet("context")]
    [EnableRateLimiting("owner-weather")]
    [ProducesResponseType<WeatherContext>(StatusCodes.Status200OK)]
    public Task<WeatherContext> Context(CancellationToken cancellationToken, string? location = null,
        DateOnly startDate = default, DateOnly endDate = default, long? placeId = null, bool refresh = false) =>
        weather.GetAsync(location, startDate, endDate, placeId, refresh, cancellationToken);
}

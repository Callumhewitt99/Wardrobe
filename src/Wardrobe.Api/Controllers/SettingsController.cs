using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wardrobe.Api.Configuration;
using Wardrobe.Application.Images;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Weather;

namespace Wardrobe.Api.Controllers;

public sealed record ProviderSetting(string Feature, string ConfiguredMode, string ActiveMode, bool? HostConsent, string Detail);
public sealed record SettingsView(OwnerPreferences Profile, IReadOnlyList<ProviderSetting> Providers, int HourlyCloudCallLimit);

[ApiController]
[Authorize]
[Route("api/v1/settings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SettingsController(IOwnerPreferences preferences, IClothingVisionProvider vision, IStylistProvider stylist,
    IBackgroundRemovalProcessor background, IWeatherContext weather, WardrobeOptions options) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<SettingsView>(StatusCodes.Status200OK)]
    public async Task<SettingsView> Get(CancellationToken cancellationToken) =>
        new(await preferences.ReadAsync(cancellationToken), Providers(), options.MaxProviderCallsPerHour);

    [HttpPatch("profile")]
    [RequestSizeLimit(4096)]
    [ProducesResponseType<OwnerPreferences>(StatusCodes.Status200OK)]
    public Task<OwnerPreferences> UpdateProfile(UpdateOwnerPreferences request, CancellationToken cancellationToken) =>
        preferences.UpdateAsync(request, cancellationToken);

    private IReadOnlyList<ProviderSetting> Providers()
    {
        var aiMode = options.Providers.Ai.ToString();
        var visionStatus = vision.Status;
        var outfitStatus = stylist.Status;
        var visionMode = !visionStatus.IsAvailable ? "Manual" :
            options.Providers.Ai == AiMode.Real && visionStatus.SendsPhotos ? "Cloud" : "Fake";
        var textMode = !outfitStatus.IsAvailable ? "RuleBased" : outfitStatus.Source == StylistSource.AI ? "Cloud" : "Fake";
        var tripMode = textMode == "Cloud" && !options.AllowCloudTripPlanning ? "RuleBased" : textMode;
        var weatherStatus = weather.Status;
        return
        [
            new("Recognition", aiMode, visionMode, options.Vision.AllowCloudPhotos, visionStatus.SafeMessage ??
                (visionMode == "Cloud" ? "Eligible uploads can send a sanitized garment photo to OpenAI." :
                    "The development adapter produces labelled fake tags locally.")),
            new("Stylist", aiMode, textMode, options.Stylist.AllowCloudStyling,
                outfitStatus.UnavailableReason ?? (textMode switch
                {
                    "Cloud" => "Generation can send the occasion and a bounded garment shortlist to OpenAI.",
                    "Fake" => "The development adapter generates labelled fake suggestions from the local wardrobe.",
                    _ => "Outfits use local wardrobe rules."
                })),
            new("Trips", aiMode, tripMode, options.AllowCloudTripPlanning, tripMode switch
            {
                "Cloud" => "Generation can send activity text, manual conditions and a garment shortlist to OpenAI.",
                "Fake" => "The development adapter can contribute fake suggestions with local planning.",
                _ => "Trip outfits use local rules and manual weather."
            }),
            new("Background removal", options.Providers.Background.ToString(),
                background.IsAvailable ? "Local" : "Unavailable", null,
                background.IsAvailable ? "The local image processor is available." :
                    "Originals and thumbnails are available. True background removal is currently unavailable."),
            new("Weather", weatherStatus.ConfiguredMode.ToString(), weatherStatus.ActiveMode.ToString(),
                weatherStatus.HostConsent, weatherStatus.ActiveMode switch
                {
                    WeatherMode.OpenMeteo => "A forecast lookup sends the saved destination name, then place coordinates and covered dates to Open-Meteo.",
                    WeatherMode.Fake => "The development adapter supplies labelled fixture weather locally.",
                    _ => "Manual weather is available. The app is configured to make no external forecast requests."
                })
        ];
    }
}

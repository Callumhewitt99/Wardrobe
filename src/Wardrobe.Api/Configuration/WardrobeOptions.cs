using Wardrobe.Application.Images;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Weather;
using Wardrobe.Infrastructure.Storage;
using Wardrobe.Infrastructure.Styling;

namespace Wardrobe.Api.Configuration;

/// <summary>Explicit mapping of the specification's WARDROBE_* environment contract.</summary>
public sealed record WardrobeOptions
{
    public required string DataRoot { get; init; }
    public string? BrowserRoot { get; init; }
    public required bool AllowLan { get; init; }
    public required ProviderModes Providers { get; init; }
    public required int MaxUploadMiB { get; init; }
    public required int MaxImageMegapixels { get; init; }
    public required int JobMaxAttempts { get; init; }
    public required int MaxProviderCallsPerHour { get; init; }
    public required OwnerAuthenticationOptions Authentication { get; init; }
    public required VisionOptions Vision { get; init; }
    public required StylistLimits StylistLimits { get; init; }
    public required StylistProviderOptions Stylist { get; init; }
    public required bool AllowCloudTripPlanning { get; init; }
    public required WeatherOptions Weather { get; init; }
    public required LocalBackgroundRemovalOptions BackgroundRemoval { get; init; }

    public static WardrobeOptions Read(IConfiguration config, IWebHostEnvironment environment)
    {
        var hourlyProviderLimit = ReadInteger("WARDROBE_MAX_PROVIDER_CALLS_PER_HOUR", 20, 1, 1000);
        var weatherMode = ReadMode("WARDROBE_WEATHER_MODE", WeatherMode.Manual);
        var options = new WardrobeOptions
        {
            DataRoot = Path.GetFullPath(Value("WARDROBE_DATA_ROOT", "./data"), environment.ContentRootPath),
            BrowserRoot = string.IsNullOrWhiteSpace(config["WARDROBE_BROWSER_ROOT"]) ? null :
                Path.GetFullPath(config["WARDROBE_BROWSER_ROOT"]!, environment.ContentRootPath),
            AllowLan = ReadBoolean("WARDROBE_ALLOW_LAN", false),
            Providers = new ProviderModes(
                ReadMode("WARDROBE_AI_MODE", AiMode.Disabled),
                ReadMode("WARDROBE_BACKGROUND_MODE", BackgroundMode.Disabled),
                weatherMode),
            Weather = new WeatherOptions(weatherMode, ReadBoolean("WARDROBE_ALLOW_WEATHER_LOOKUP", false),
                TimeSpan.FromMinutes(ReadInteger("WARDROBE_WEATHER_CACHE_MINUTES", 30, 5, 120))),
            BackgroundRemoval = new(config["WARDROBE_BACKGROUND_PYTHON"]?.Trim(), config["WARDROBE_BACKGROUND_MODEL"]?.Trim()),
            MaxUploadMiB = ReadInteger("WARDROBE_MAX_UPLOAD_MIB", 15, 1, 15),
            MaxImageMegapixels = ReadInteger("WARDROBE_MAX_IMAGE_MEGAPIXELS", 25, 1, 25),
            JobMaxAttempts = ReadInteger("WARDROBE_JOB_MAX_ATTEMPTS", 3, 1, 3),
            MaxProviderCallsPerHour = hourlyProviderLimit,
            Authentication = new OwnerAuthenticationOptions(
                ReadInteger("WARDROBE_SESSION_IDLE_MINUTES", 30, 5, 1440),
                ReadInteger("WARDROBE_LOGIN_ATTEMPTS", 5, 1, 20),
                ReadInteger("WARDROBE_LOGIN_WINDOW_SECONDS", 60, 10, 3600)),
            StylistLimits = new StylistLimits(ReadInteger("WARDROBE_STYLIST_CANDIDATES_PER_SLOT", 8, 1, 12),
                ReadInteger("WARDROBE_STYLIST_CANDIDATE_LIMIT", 60, 18, 60)),
            AllowCloudTripPlanning = ReadBoolean("WARDROBE_ALLOW_CLOUD_TRIP_PLANNING", false),
            Stylist = new StylistProviderOptions
            {
                ApiKey = config["WARDROBE_AI_API_KEY"],
                Model = config["WARDROBE_STYLIST_MODEL"]?.Trim(),
                AllowCloudStyling = ReadBoolean("WARDROBE_ALLOW_CLOUD_STYLING", false),
                MaxCallsPerHour = hourlyProviderLimit,
                FakeScenario = Value("WARDROBE_FAKE_STYLIST_SCENARIO", "valid").Trim().ToLowerInvariant()
            },
            Vision = new VisionOptions
            {
                Mode = ReadMode("WARDROBE_AI_MODE", AiMode.Disabled),
                ApiKey = config["WARDROBE_AI_API_KEY"],
                ModelId = config["WARDROBE_VISION_MODEL"]?.Trim(),
                AllowCloudPhotos = ReadBoolean("WARDROBE_ALLOW_CLOUD_PHOTOS", false),
                MaxCallsPerHour = hourlyProviderLimit,
                FakeScenario = Value("WARDROBE_FAKE_VISION_SCENARIO", "valid").Trim().ToLowerInvariant()
            }
        };

        if (options.AllowLan)
            throw new InvalidOperationException("Direct LAN binding is disabled. Use loopback and the documented trusted HTTPS reverse proxy.");
        if (options.BrowserRoot is string browserRoot && DataBackup.Overlaps(browserRoot, options.DataRoot))
            throw new InvalidOperationException("The published browser directory and DATA_ROOT must be separate.");

        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing") &&
            (options.Providers.Ai == AiMode.Fake || options.Providers.Background == BackgroundMode.Fake ||
             options.Providers.Weather == WeatherMode.Fake))
            throw new InvalidOperationException("Fake modes are limited to Development and Testing environments.");

        var conventionalWebRoot = Path.Combine(environment.ContentRootPath, "wwwroot");
        var configuredWebRoot = string.IsNullOrWhiteSpace(environment.WebRootPath)
            ? conventionalWebRoot : environment.WebRootPath;
        var pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var relativeApplicationPath = Path.GetRelativePath(options.DataRoot, environment.ContentRootPath);
        if (Path.TrimEndingDirectorySeparator(options.DataRoot).Equals(
                Path.TrimEndingDirectorySeparator(Path.GetPathRoot(options.DataRoot)!), pathComparison) ||
            (!Path.IsPathRooted(relativeApplicationPath) && relativeApplicationPath != ".." &&
             !relativeApplicationPath.StartsWith(".." + Path.DirectorySeparatorChar, pathComparison)))
            throw new InvalidOperationException("WARDROBE_DATA_ROOT must be a dedicated directory, not a filesystem root or application ancestor.");
        foreach (var webRoot in new[] { conventionalWebRoot, configuredWebRoot })
        {
            var publicRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(webRoot, environment.ContentRootPath));
            if (options.DataRoot.Equals(publicRoot, pathComparison) ||
                options.DataRoot.StartsWith(Path.EndsInDirectorySeparator(publicRoot)
                    ? publicRoot : publicRoot + Path.DirectorySeparatorChar, pathComparison))
                throw new InvalidOperationException("WARDROBE_DATA_ROOT must be outside both wwwroot and the configured web root.");
        }

        return options;

        string Value(string key, string fallback) => config[key] is { Length: > 0 } value ? value : fallback;

        bool ReadBoolean(string key, bool fallback) => bool.TryParse(Value(key, fallback.ToString()), out var value)
            ? value : throw new InvalidOperationException($"{key} must be true or false.");

        int ReadInteger(string key, int fallback, int min, int max) =>
            int.TryParse(Value(key, fallback.ToString(System.Globalization.CultureInfo.InvariantCulture)), out var value) && value >= min && value <= max
                ? value : throw new InvalidOperationException($"{key} must be an integer between {min} and {max}.");

        T ReadMode<T>(string key, T fallback) where T : struct, Enum
        {
            var raw = Value(key, fallback.ToString());
            // Do not accept numeric enum values or unimplemented modes.
            return Enum.GetNames<T>().Any(name => name.Equals(raw, StringComparison.OrdinalIgnoreCase)) &&
                   Enum.TryParse<T>(raw, true, out var mode)
                ? mode : throw new InvalidOperationException($"{key} supports only {string.Join(", ", Enum.GetNames<T>())}.");
        }
    }
}

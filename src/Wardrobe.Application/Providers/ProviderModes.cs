namespace Wardrobe.Application.Providers;

public enum AiMode { Disabled, Fake, Real }
public enum BackgroundMode { Disabled, Fake, Local }
public enum WeatherMode { Manual, Fake, OpenMeteo }

/// <summary>Selected modes only; never includes credentials or provider payloads.</summary>
public sealed record ProviderModes(AiMode Ai, BackgroundMode Background, WeatherMode Weather);

public interface IProviderModeCatalog
{
    ProviderModes Modes { get; }
}

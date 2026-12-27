namespace Wardrobe.Application.Providers;

public enum AiMode { Disabled, Fake }
public enum BackgroundMode { Disabled, Fake }
public enum WeatherMode { Manual, Fake }

/// <summary>Configuration boundary only. No provider operations are implemented in WP-00.</summary>
public sealed record ProviderModes(AiMode Ai, BackgroundMode Background, WeatherMode Weather);

public interface IProviderModeCatalog
{
    ProviderModes Modes { get; }
}

using Wardrobe.Application.Providers;

namespace Wardrobe.Application.Recognition;

// This is deliberately not a record: generated ToString must never print a credential.
public sealed class VisionOptions
{
    public required AiMode Mode { get; init; }
    public string? ApiKey { get; init; }
    public string? ModelId { get; init; }
    public bool AllowCloudPhotos { get; init; }
    public int MaxCallsPerHour { get; init; } = 20;
    public string FakeScenario { get; init; } = "valid";
    public int TimeoutSeconds { get; init; } = 30;
    public int MaxImageBytes { get; init; } = 5 * 1024 * 1024;
    public int MaxResponseBytes { get; init; } = 256 * 1024;
    public int MaxOutputTokens { get; init; } = 2048;

    public override string ToString() => "Vision configuration (credentials omitted)";
}

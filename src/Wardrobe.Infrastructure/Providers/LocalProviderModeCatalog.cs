using Wardrobe.Application.Providers;

namespace Wardrobe.Infrastructure.Providers;

/// <summary>Immutable, deterministic mode selection. Does not access the network or personal data.</summary>
public sealed class LocalProviderModeCatalog(ProviderModes modes) : IProviderModeCatalog
{
    public ProviderModes Modes { get; } = modes;
}

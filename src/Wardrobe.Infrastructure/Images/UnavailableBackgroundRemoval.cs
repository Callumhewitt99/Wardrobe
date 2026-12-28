using Wardrobe.Application.Images;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Infrastructure.Images;

public sealed class UnavailableBackgroundRemoval(IProviderModeCatalog modes) : IBackgroundRemovalProcessor
{
    public bool IsAvailable => false;
    public string UnavailableCode => modes.Modes.Background == BackgroundMode.Fake
        ? "fake_background_removal_unavailable" : "background_removal_unavailable";

    public Task<PreparedImage> ProcessAsync(string originalStorageKey, CancellationToken cancellationToken) =>
        throw new WardrobeRequestException(503, UnavailableCode,
            "Background removal is unavailable. The original and manual review remain available.");
}

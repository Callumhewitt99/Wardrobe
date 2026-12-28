using Wardrobe.Application.Images;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Infrastructure.Images;

public sealed class BackgroundRemoval(IProviderModeCatalog modes, LocalMaskProcess mask, IImageProcessor images)
    : IBackgroundRemovalProcessor
{
    public BackgroundRemovalStatus Status => modes.Modes.Background switch
    {
        BackgroundMode.Local when mask.IsConfigured => new(true, null,
            "The local remover is configured. It processes garment pixels on the host."),
        BackgroundMode.Local => new(false, LocalBackgroundRemovalOptions.ConfigurationRequiredCode,
            "Set up the local background remover and its pinned model. The original image remains available."),
        BackgroundMode.Fake => new(false, "fake_background_removal_unavailable",
            "The development mode simulates unavailable background removal. The original image remains available."),
        _ => new(false, "background_removal_unavailable",
            "Background removal is off. The original and thumbnail remain available.")
    };

    public Task<PreparedImage> ProcessAsync(string originalStorageKey, CancellationToken cancellationToken)
    {
        var status = Status;
        if (!status.IsAvailable) throw new WardrobeRequestException(503, status.UnavailableCode!, status.Detail);
        return images.CreateBackgroundRemovedImageAsync(originalStorageKey, cancellationToken);
    }
}

using Wardrobe.Application.Recognition;
using Wardrobe.Core.Entities;

namespace Wardrobe.Infrastructure.Recognition;

public sealed class DisabledClothingVisionProvider : IClothingVisionProvider
{
    public VisionProviderStatus Status => new("disabled", "Disabled", null, false, false,
        "vision_disabled", "Recognition is disabled. Enter and approve metadata manually.");

    public Task<VisionProposal> AnalyseAsync(GarmentImageInput image, CancellationToken cancellationToken) =>
        throw new VisionProviderException(Status.UnavailableCode!, Status.SafeMessage!);
}

public sealed class FakeClothingVisionProvider(VisionOptions options) : IClothingVisionProvider
{
    public VisionProviderStatus Status => new("fake", "Fake", "deterministic-v1",
        options.FakeScenario is "valid" or "invalid" or "timeout" or "unavailable", false,
        options.FakeScenario is "valid" or "invalid" or "timeout" or "unavailable" ? null : "fake_vision_configuration_invalid",
        options.FakeScenario is "valid" or "invalid" or "timeout" or "unavailable" ? null : "Choose a supported fake recognition scenario.");

    public Task<VisionProposal> AnalyseAsync(GarmentImageInput image, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Status.IsAvailable) throw new VisionProviderException(Status.UnavailableCode!, Status.SafeMessage!);
        if (options.FakeScenario == "timeout")
            throw new VisionProviderException("fake_vision_timeout", "The fake recognition provider simulated a timeout.", true);
        if (options.FakeScenario == "unavailable")
            throw new VisionProviderException("fake_vision_unavailable", "The fake recognition provider is unavailable.", true, TimeSpan.FromSeconds(20));
        var fields = new ClothingSuggestionFields(1, "Garment (fake suggestion)", ClothingCategory.Other,
            null, null, null, Colour.Unknown, null, null, Formality.Unknown, [Season.Unknown], Warmth.Unknown,
            "Fake metadata for development; no image analysis or external request occurred.",
            ClothingSuggestionValidator.FieldNames.ToArray());
        var json = ClothingSuggestionValidator.Serialize(fields);
        if (options.FakeScenario == "invalid") json = json.Replace("\"category\":\"Other\"", "\"category\":\"InventedCategory\"");
        return Task.FromResult(new VisionProposal(json, new VisionUsage()));
    }
}

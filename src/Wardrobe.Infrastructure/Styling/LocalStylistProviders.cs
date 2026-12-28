using Wardrobe.Application.Styling;
using Wardrobe.Core.Entities;

namespace Wardrobe.Infrastructure.Styling;

public sealed class DisabledStylistProvider : IStylistProvider
{
    public StylistProviderStatus Status => new(StylistSource.RuleBased, false, null);

    public Task<string> ProposeAsync(StylistProviderRequest request, CancellationToken cancellationToken) =>
        throw new StylistProviderException("stylist_disabled");
}

public sealed class FakeStylistProvider(StylistProviderOptions options) : IStylistProvider
{
    public StylistProviderStatus Status => options.FakeScenario is "valid" or "invalid-id" or "duplicate-slot" or "timeout" or "no-result"
        ? new(StylistSource.Fake, true, null)
        : new(StylistSource.RuleBased, false, "The fake stylist scenario is unsupported. A rule-based combination is shown.");

    public Task<string> ProposeAsync(StylistProviderRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (options.FakeScenario == "timeout") throw new StylistProviderException("fake_stylist_timeout");
        var optionsFound = RuleBasedStylist.Propose(request).ToArray();
        if (options.FakeScenario == "no-result") optionsFound = [];
        if (optionsFound.Length != 0 && options.FakeScenario is ("invalid-id" or "duplicate-slot"))
        {
            var first = optionsFound[0];
            var items = first.Items.ToList();
            if (options.FakeScenario == "invalid-id")
            {
                var invented = Enumerable.Range(1, request.Candidates.Count + 1)
                    .Select(value => new Guid(value, 0, 0, new byte[8]))
                    .First(id => request.Candidates.All(item => item.Id != id));
                items[0] = items[0] with { ClothingItemId = invented };
            }
            else
            {
                var index = items.FindIndex(item => item.Slot != OutfitSlot.Footwear);
                items[index] = items[index] with { Slot = OutfitSlot.Footwear };
            }
            optionsFound[0] = first with { Items = items };
        }
        return Task.FromResult(OutfitProposalValidator.Serialize(new ProviderBatch(1, optionsFound, [])));
    }
}

public sealed class StylistProviderOptions
{
    public string? ApiKey { get; init; }
    public string? Model { get; init; }
    public bool AllowCloudStyling { get; init; }
    public int MaxCallsPerHour { get; init; } = 20;
    public string FakeScenario { get; init; } = "valid";
}

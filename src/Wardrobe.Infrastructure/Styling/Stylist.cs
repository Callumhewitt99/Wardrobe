using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Styling;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Wardrobe;

namespace Wardrobe.Infrastructure.Styling;

public sealed class Stylist(WardrobeDbContext database, IStylistProvider provider, StylistLimits limits, TimeProvider timeProvider)
    : IStylist
{
    public async Task<OutfitGeneration> GenerateAsync(GenerateOutfitsRequest request, CancellationToken cancellationToken)
    {
        var occasion = OutfitCatalog.RequiredText(request.Occasion, 500, "occasion");
        OutfitRules.ValidateWeather(request.Weather);
        if (request.Count is < 1 or > 3 || request.DressCode is Formality formality && !Enum.IsDefined(formality))
            throw OutfitCatalog.Invalid("Request one to three outfits using a supported dress code.");
        var locks = request.LockedItems ?? [];
        var excluded = request.ExcludedItemIds?.ToArray() ?? [];
        if (locks.Count > OutfitRules.MaxItems || excluded.Length > 100 ||
            excluded.Contains(Guid.Empty) || excluded.Distinct().Count() != excluded.Length)
            throw OutfitCatalog.Invalid("Supply at most ten locks and one hundred distinct exclusion IDs.");

        var owner = await database.Owners.AsNoTracking().Select(row => new
        {
            row.DefaultDressPreference, row.PreferredColours, row.DislikedColours, row.TimeZoneId
        }).SingleOrDefaultAsync(cancellationToken) ?? throw OutfitCatalog.NotFound();
        var today = LocalDate(owner.TimeZoneId);
        var context = new StylistContext(occasion, request.DressCode ?? Formality.Unknown,
            request.Weather, locks, request.Count);
        var rows = await database.ClothingItems.AsNoTracking()
            .Where(OutfitRules.Eligible).Where(item => !excluded.Contains(item.Id))
            .Select(item => new { item.Id, item.Name, item.Category, item.PrimaryColour, item.Formality, item.Warmth, item.Seasons })
            .ToListAsync(cancellationToken);
        var lockIssue = OutfitRules.Validate(locks, rows.ToDictionary(item => item.Id, item => item.Category), requireComplete: false);
        if (lockIssue is not null) throw new OutfitSelectionException(422, "invalid_locked_items", lockIssue);
        var lastWeek = today.AddDays(-7);
        var wear = await (from item in database.WearEventItems
                          join history in database.WearEvents on item.WearEventId equals history.Id
                          where history.WornDate >= lastWeek && history.WornDate <= today
                          group history by item.ClothingItemId into dates
                          select new { Id = dates.Key, Date = dates.Max(row => row.WornDate) })
            .ToDictionaryAsync(row => row.Id, row => row.Date, cancellationToken);
        var ranked = CandidateRanking.Select(rows.Select(item => new StyleCandidate(item.Id, item.Name, item.Category,
            item.PrimaryColour, item.Formality, item.Warmth, item.Seasons, wear.TryGetValue(item.Id, out var date) ? date : null)),
            context, limits, today, owner.DefaultDressPreference, owner.PreferredColours, owner.DislikedColours);
        var data = new StylistProviderRequest(context.Occasion, context.DressCode, context.Weather, context.Count,
            locks.Select(item => new ProviderSelection(item.ClothingItemId, item.Slot)).ToArray(),
            ranked.Select(item => new ProviderCandidate(item.Id, item.Name[..Math.Min(item.Name.Length, 80)],
                item.Category, item.Colour, item.Formality, item.Warmth)).ToArray(), null);

        // Feasibility is a local decision. Avoid calling a provider when a complete outfit cannot be made.
        var fallback = RuleBasedStylist.Propose(data with { Count = 1 });
        if (fallback.Count == 0) throw NoOutfit(data);
        cancellationToken.ThrowIfCancellationRequested();
        var warnings = new List<string>();
        var status = provider.Status;
        var source = StylistSource.RuleBased;
        var proposals = fallback;
        if (status.IsAvailable)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(65));
            try
            {
                proposals = await RequestAsync(data, deadline.Token);
                source = status.Source;
                if (source == StylistSource.Fake) warnings.Add("Fake stylist selected real wardrobe IDs locally for development.");
            }
            catch (StylistProviderException error)
            {
                warnings.Add(error.Code switch
                {
                    "stylist_budget_exhausted" => "The hourly cloud allowance was reached. A rule-based combination is shown.",
                    "stylist_timeout" or "fake_stylist_timeout" => "The stylist provider timed out. A rule-based combination is shown.",
                    _ => "The stylist provider could not supply a valid outfit. A rule-based combination is shown."
                });
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                warnings.Add("The stylist provider timed out. A rule-based combination is shown.");
            }
        }
        else if (status.UnavailableReason is not null)
            warnings.Add(status.UnavailableReason);

        var ids = proposals.SelectMany(item => item.Items).Select(item => item.ClothingItemId).Distinct().ToArray();
        var garments = await OutfitViews.LoadAsync(database, ids, cancellationToken);
        var eligible = garments.Values.Where(item => item.Eligible).ToDictionary(item => item.Id, item => item.Category);
        var lockedIds = locks.Select(item => item.ClothingItemId).ToHashSet();
        var results = new List<OutfitSuggestion>();
        foreach (var proposal in proposals)
        {
            var selections = proposal.Items.Select(item => new OutfitSelection(item.ClothingItemId, item.Slot,
                lockedIds.Contains(item.ClothingItemId))).ToArray();
            if (OutfitRules.Validate(selections, eligible) is not null) continue;
            var items = selections.Select(item => OutfitViews.Garment(garments[item.ClothingItemId], item)).ToArray();
            results.Add(new OutfitSuggestion(proposal.Title, proposal.Explanation, items));
        }
        if (results.Count == 0)
            throw new OutfitSelectionException(409, "outfit_inventory_changed",
                "Your wardrobe changed during generation. Refresh the selection and try again.");
        if (results.Count < request.Count)
            warnings.Add(source == StylistSource.RuleBased
                ? "Rule-based generation returns one complete combination per request."
                : "The stylist returned fewer distinct complete combinations than requested.");
        if (results.Count < proposals.Count)
            warnings.Add("Some combinations were removed because wardrobe availability changed.");
        if (OutfitRules.NeedsOuterwear(context.Weather))
        {
            if (results.Any(result => !result.Items.Any(item => item.Slot == OutfitSlot.Outerwear &&
                    (context.Weather?.TemperatureC is not <= 10 ||
                     garments[item.ClothingItemId].Warmth is Warmth.Medium or Warmth.Heavy))))
                warnings.Add("Some combinations lack a suitable outer layer for the supplied conditions.");
            if (context.Weather?.Precipitation is Precipitation.Rain or Precipitation.Snow or Precipitation.Mixed)
                warnings.Add("Check water resistance for wet conditions. Your wardrobe details do not establish it.");
        }
        if (context.Weather is not null) warnings.Add("Weather guidance uses the conditions you entered.");
        return new OutfitGeneration(source, results, warnings);
    }

    private async Task<IReadOnlyList<ProviderOutfit>> RequestAsync(StylistProviderRequest data, CancellationToken cancellationToken)
    {
        try
        {
            return OutfitProposalValidator.Validate(await provider.ProposeAsync(data, cancellationToken), data);
        }
        catch (StylistProviderException error) when (error.CanRepair)
        {
            // Send the finite candidate set again with a safe validation code, never raw model output.
            var repaired = data with { Correction = error.Code };
            return OutfitProposalValidator.Validate(await provider.ProposeAsync(repaired, cancellationToken), data);
        }
    }

    private DateOnly LocalDate(string zone)
    {
        var now = timeProvider.GetUtcNow();
        try { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, zone).DateTime); }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return DateOnly.FromDateTime(now.UtcDateTime);
        }
    }

    private static OutfitSelectionException NoOutfit(StylistProviderRequest data)
    {
        var missing = new List<string>();
        var categories = data.Candidates.Select(item => item.Category).ToHashSet();
        if (!categories.Contains(ClothingCategory.Footwear)) missing.Add(nameof(ClothingCategory.Footwear));
        var onePieceLocked = data.LockedItems.Any(item => item.Slot == OutfitSlot.OnePiece);
        var separatesLocked = data.LockedItems.Any(item => item.Slot is OutfitSlot.BaseTop or OutfitSlot.Bottom);
        if (!onePieceLocked && (separatesLocked || !categories.Contains(ClothingCategory.OnePiece)))
        {
            if (!data.Candidates.Any(item => item.Category == ClothingCategory.Top &&
                    data.LockedItems.All(locked => locked.ClothingItemId != item.Id || locked.Slot == OutfitSlot.BaseTop)))
                missing.Add(nameof(ClothingCategory.Top));
            if (!categories.Contains(ClothingCategory.Bottom)) missing.Add(nameof(ClothingCategory.Bottom));
        }
        if (!separatesLocked && !categories.Contains(ClothingCategory.OnePiece) &&
            (missing.Contains(nameof(ClothingCategory.Top)) || missing.Contains(nameof(ClothingCategory.Bottom))))
            missing.Add(nameof(ClothingCategory.OnePiece));
        return new OutfitSelectionException(422, "outfit_infeasible",
            "No complete outfit fits this selection. Add or make eligible footwear and a one-piece or top and bottom, or adjust locks and exclusions.", missing);
    }
}

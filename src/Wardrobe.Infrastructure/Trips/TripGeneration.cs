using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Application.Weather;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Styling;

namespace Wardrobe.Infrastructure.Trips;

public sealed record TripPlanningOptions(bool AllowCloudTripPlanning);

public sealed class TripGeneration(WardrobeDbContext database, ITripCatalog catalog, IStylistProvider provider,
    StylistLimits limits, TripPlanningOptions options, IWeatherContext weatherContext, TimeProvider timeProvider) : ITripGeneration
{
    private const int MaxProviderCalls = 4;
    private static readonly TimeSpan GenerationBudget = TimeSpan.FromSeconds(115);

    public async Task<TripDetail> GenerateAsync(Guid id, GenerateTripRequest request, CancellationToken cancellationToken)
    {
        if (request.ExpectedVersion < 1) throw OutfitCatalog.Invalid("Supply the current trip version.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(GenerationBudget);
        try
        {
            await GenerateAndSaveAsync(id, request, deadline.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TripException(504, "trip_planning_timeout", "Planning exceeded its time budget. The previous plan was kept.");
        }
        return await catalog.GetAsync(id, cancellationToken);
    }

    private async Task GenerateAndSaveAsync(Guid id, GenerateTripRequest generation, CancellationToken token)
    {
        var expectedVersion = generation.ExpectedVersion;
        var trip = await database.Trips.AsNoTracking().SingleOrDefaultAsync(trip => trip.Id == id, token)
            ?? throw OutfitCatalog.NotFound();
        ConcurrencyConflictException.RequireVersion(trip.Version, expectedVersion);
        var settings = TripState.Settings(trip);
        var dates = TripPlanRules.Dates(trip.StartDate, trip.EndDate);
        var dayStyles = settings.DayStyles.ToDictionary(style => style.Date);
        var rows = await database.TripDays.AsNoTracking().Where(day => day.TripId == id)
            .OrderBy(day => day.Date).ToListAsync(token);
        if (!dates.SequenceEqual(rows.Select(day => day.Date)))
        {
            var current = await database.Trips.AsNoTracking().Where(row => row.Id == id)
                .Select(row => (long?)row.Version).SingleOrDefaultAsync(token) ?? throw OutfitCatalog.NotFound();
            ConcurrencyConflictException.RequireVersion(current, expectedVersion);
            throw new TripException(422, "trip_days_incomplete", "The trip's saved days do not match its dates.");
        }
        var days = rows.Select(day => TripState.Input(day, dayStyles.GetValueOrDefault(day.Date))).ToArray();
        var resolved = generation.WeatherContextId is Guid contextId
            ? weatherContext.FindForTrip(contextId, trip.Destination, trip.StartDate, trip.EndDate, trip.OwnerId) : null;
        var lookup = resolved?.Days.ToDictionary(day => day.Date, day => day.Weather);
        var slots = TripPlanRules.Slots(days.Select(day => day with
        {
            Weather = day.Weather ?? lookup?.GetValueOrDefault(day.Date)
        }));
        var owner = await database.Owners.AsNoTracking().Select(row => new
        {
            row.DefaultDressPreference, row.PreferredColours, row.DislikedColours
        }).SingleAsync(token);
        var inventory = await database.ClothingItems.AsNoTracking().Where(OutfitRules.Eligible)
            .Select(item => new StyleCandidate(item.Id, item.Name, item.Category, item.PrimaryColour,
                item.Formality, item.Warmth, item.Seasons, null)).ToListAsync(token);
        var eligible = inventory.ToDictionary(item => item.Id, item => item.Category);
        var status = provider.Status;
        var providerEnabled = status.IsAvailable &&
            (status.Source == StylistSource.Fake || options.AllowCloudTripPlanning);
        var calls = 0;
        var providerOutfits = 0;
        var used = new Dictionary<Guid, int>();
        var outfits = new List<PlannedOutfit>(slots.Count);
        var warnings = new List<string>();
        if (generation.WeatherContextId.HasValue && resolved is null)
            warnings.Add("The selected forecast was unavailable or expired. Manual weather and unknown conditions were used.");
        if (resolved is not null && days.Any(day => day.Weather is null && lookup!.GetValueOrDefault(day.Date) is not null))
        {
            warnings.Add($"Planning used {resolved.Source} weather retrieved at {resolved.RetrievedUtc:u} for covered days without manual weather.");
            if (days.Any(day => day.Weather is null && lookup!.GetValueOrDefault(day.Date) is null))
                warnings.Add("Some days were outside forecast coverage and were planned with unknown weather.");
        }
        var allowReuse = settings.Preferences.AllowClothingReuse;
        var missingOuterwear = false;

        if (!allowReuse && !HasCapacity(inventory, [], slots.Count))
            throw new TripException(422, "trip_reuse_disabled_infeasible",
                "There are too few ready garments to cover every outfit without reuse. Allow reuse or add available items.",
                dates);

        foreach (var slot in slots)
        {
            token.ThrowIfCancellationRequested();
            var available = allowReuse ? inventory : inventory.Where(item => !used.ContainsKey(item.Id)).ToList();
            var ranked = CandidateRanking.Select(available,
                new StylistContext(slot.Activity, slot.DressCode, slot.Weather, [], 1),
                limits, slot.Date, owner.DefaultDressPreference, owner.PreferredColours, owner.DislikedColours,
                allowReuse ? CapsulePriority : null);
            var candidates = ranked.Select(item => new ProviderCandidate(item.Id, item.Name[..Math.Min(item.Name.Length, 80)],
                item.Category, item.Colour, item.Formality, item.Warmth)).ToArray();
            var preferred = allowReuse ? candidates.Where(item => used.ContainsKey(item.Id)).Select(item => item.Id).ToArray()
                : Array.Empty<Guid>();
            var request = new StylistProviderRequest(slot.Activity, slot.DressCode, slot.Weather, 1, [], candidates, null,
                preferred.Length == 0 ? null : preferred);

            var choice = RuleBasedStylist.Propose(request).FirstOrDefault()
                ?? throw new TripException(422, "trip_outfit_infeasible",
                    "This date needs ready footwear and either a one-piece or a top and bottom. The saved plan was kept.", [slot.Date]);
            if (providerEnabled && calls < MaxProviderCalls)
            {
                calls++;
                try
                {
                    var proposal = OutfitProposalValidator.Validate(await provider.ProposeAsync(request, token), request)[0];
                    var proposedIds = proposal.Items.Select(item => item.ClothingItemId).ToHashSet();
                    var remaining = slots.Count - outfits.Count - 1;
                    if (allowReuse || HasCapacity(available, proposedIds, remaining))
                    {
                        choice = proposal;
                        providerOutfits++;
                    }
                    else
                    {
                        warnings.Add("A provider option would leave too few pieces for later outfits. Local planning finished the trip.");
                        providerEnabled = false;
                    }
                }
                catch (StylistProviderException)
                {
                    warnings.Add("The stylist provider could not supply a usable option. Local planning finished the trip.");
                    providerEnabled = false;
                }
            }

            var items = choice.Items.Select(item => new OutfitSelection(item.ClothingItemId, item.Slot)).ToArray();
            outfits.Add(new PlannedOutfit(slot.Date, slot.SortOrder, choice.Explanation, items));
            foreach (var item in items)
                used[item.ClothingItemId] = used.GetValueOrDefault(item.ClothingItemId) + 1;
            if (OutfitRules.NeedsOuterwear(slot.Weather) && !choice.Items.Any(item => item.Slot == OutfitSlot.Outerwear &&
                    (slot.Weather?.TemperatureC is not <= 10 || candidates.Any(candidate => candidate.Id == item.ClothingItemId &&
                        candidate.Warmth is Warmth.Medium or Warmth.Heavy))))
                missingOuterwear = true;
        }

        TripPlanRules.Validate(slots, outfits, eligible, allowReuse);
        if (settings.Preferences.MaxDistinctClothingItems is int target && used.Count > target)
            warnings.Add($"The plan uses {used.Count} distinct pieces, above your target of {target}.");
        if (outfits.Select(outfit => OutfitRules.CombinationKey(outfit.Items)).Distinct().Count() < outfits.Count)
            warnings.Add("Some outfits repeat with the available wardrobe and reuse preferences.");
        if (missingOuterwear)
            warnings.Add("Some outfits lack a suitable outer layer for the available weather information.");
        if (slots.Any(slot => slot.Weather?.Precipitation is Precipitation.Rain or Precipitation.Snow or Precipitation.Mixed))
            warnings.Add("Check water resistance for wet conditions. Garment details do not establish it.");
        if (days.Any(day => day.Weather is not null))
            warnings.Add("Saved manual weather took precedence on the days you entered it.");
        if (providerOutfits > 0 && providerOutfits < outfits.Count)
            warnings.Add("The plan combines provider suggestions with local outfit selection.");
        if (providerOutfits > 0 && status.Source == StylistSource.Fake)
            warnings.Add("Development fake styling used real wardrobe IDs locally.");
        var plan = new TripPlanInfo(timeProvider.GetUtcNow().UtcDateTime,
            providerOutfits == 0 ? null : status.Source, providerOutfits, outfits.Count - providerOutfits, false, warnings);
        await SavePlanAsync(id, expectedVersion, slots, outfits, settings with { Plan = plan }, token);

        int CapsulePriority(StyleCandidate item)
        {
            var count = used.GetValueOrDefault(item.Id);
            if (count == 0) return 0;
            return item.Category is ClothingCategory.Top or ClothingCategory.OnePiece ? -Math.Min(count * 2, 8) : 5;
        }
    }

    private async Task SavePlanAsync(Guid id, long expectedVersion, IReadOnlyList<PlanSlot> slots,
        IReadOnlyList<PlannedOutfit> outfits, TripSettings settings, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        var trip = await TripCatalog.CurrentAsync(database, id, expectedVersion, token);
        var useDates = TripPlanRules.UseDates(outfits);
        var ids = useDates.Keys.ToArray();
        var current = await database.ClothingItems.AsNoTracking().Where(OutfitRules.Eligible)
            .Where(item => ids.Contains(item.Id)).Select(item => new { item.Id, item.Category })
            .ToDictionaryAsync(item => item.Id, item => item.Category, token);
        if (current.Count != ids.Length)
            throw new TripException(409, "trip_inventory_changed", "Wardrobe availability changed during planning. The saved plan was kept.");
        TripPlanRules.Validate(slots, outfits, current, settings.Preferences.AllowClothingReuse);

        var days = await database.TripDays.AsNoTracking().Where(day => day.TripId == id)
            .ToDictionaryAsync(day => day.Date, token);
        if (days.Count != slots.Count(slot => slot.SortOrder == 0) || slots.Any(slot => !days.ContainsKey(slot.Date)))
            throw new TripException(409, "trip_days_changed", "The trip days changed during planning. The saved plan was kept.");
        var dayIds = days.Values.Select(day => day.Id).ToArray();
        await database.TripDayOutfits.Where(outfit => dayIds.Contains(outfit.TripDayId)).ExecuteDeleteAsync(token);
        foreach (var outfit in outfits)
        {
            var row = new TripDayOutfit
            {
                OwnerId = trip.OwnerId, TripDayId = days[outfit.Date].Id, SortOrder = outfit.SortOrder,
                Label = outfit.SortOrder == 0 ? "Day" : "Evening", Explanation = outfit.Explanation
            };
            database.TripDayOutfits.Add(row);
            database.TripDayOutfitItems.AddRange(outfit.Items.Select(item => new TripDayOutfitItem
            {
                OwnerId = trip.OwnerId, TripDayOutfitId = row.Id, ClothingItemId = item.ClothingItemId, Slot = item.Slot
            }));
        }

        var retained = await database.PackingEntries.Where(entry => entry.TripId == id && entry.Source == PackingSource.Generated)
            .ToDictionaryAsync(entry => entry.ClothingItemId!.Value, token);
        database.PackingEntries.RemoveRange(retained.Where(pair => !useDates.ContainsKey(pair.Key)).Select(pair => pair.Value));
        database.PackingEntries.AddRange(ids.Where(itemId => !retained.ContainsKey(itemId)).Order()
            .Select(itemId => new PackingEntry
            {
                OwnerId = trip.OwnerId, TripId = id, ClothingItemId = itemId, Source = PackingSource.Generated,
                Quantity = 1, IsPacked = false
            }));

        trip.PreferencesJson = TripState.Serialize(settings);
        TripCatalog.Touch(database, trip);
        await database.SaveChangesAsync(token);
        token.ThrowIfCancellationRequested();
        // Once commit begins, preserve an unambiguous database result if the client disconnects.
        await transaction.CommitAsync(CancellationToken.None);
    }

    private static bool HasCapacity(IEnumerable<StyleCandidate> available, IReadOnlyCollection<Guid> excluded, int outfits)
    {
        if (outfits == 0) return true;
        var counts = available.Where(item => !excluded.Contains(item.Id)).ToLookup(item => item.Category);
        return counts[ClothingCategory.Footwear].Count() >= outfits &&
            Math.Min(counts[ClothingCategory.Top].Count(), counts[ClothingCategory.Bottom].Count()) +
            counts[ClothingCategory.OnePiece].Count() >= outfits;
    }
}

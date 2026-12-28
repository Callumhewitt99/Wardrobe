using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Styling;
using Wardrobe.Infrastructure.Wardrobe;

namespace Wardrobe.Infrastructure.Trips;

public sealed class TripCatalog(WardrobeDbContext database, ICurrentOwner currentOwner) : ITripCatalog
{
    public async Task<PagedResponse<TripSummary>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        OutfitCatalog.RequirePage(page, pageSize);
        var query = database.Trips.AsNoTracking();
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(trip => trip.StartDate).ThenByDescending(trip => trip.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(trip => new TripSummary(trip.Id, trip.Title,
                trip.Destination, trip.StartDate, trip.EndDate, trip.TimeZoneId, trip.Version)).ToListAsync(cancellationToken);
        return new PagedResponse<TripSummary>(items, page, pageSize, count);
    }

    public async Task<TripDetail> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        // Keep the aggregate and its version consistent with its day and checklist reads.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var trip = await database.Trips.AsNoTracking().SingleOrDefaultAsync(trip => trip.Id == id, cancellationToken)
            ?? throw OutfitCatalog.NotFound();
        var view = await TripState.ViewAsync(database, trip, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    public async Task<TripDetail> CreateAsync(CreateTripRequest request, CancellationToken cancellationToken)
    {
        var dates = TripPlanRules.Dates(request.StartDate, request.EndDate);
        var edits = DayInputs(request.Days, dates);
        var reuseDefault = await database.Owners.AsNoTracking().Select(owner => owner.AllowClothingReuse)
            .SingleAsync(cancellationToken);
        var preferences = Preferences(request.Preferences ?? new TripPreferences(reuseDefault));
        var ownerId = currentOwner.OwnerId ?? throw OutfitCatalog.NotFound();
        var trip = new Trip
        {
            OwnerId = ownerId, Title = OutfitCatalog.RequiredText(request.Title, 160, "trip title"),
            Destination = OutfitCatalog.RequiredText(request.Destination, 200, "destination"),
            StartDate = request.StartDate, EndDate = request.EndDate, TimeZoneId = TimeZone(request.TimeZoneId),
            PreferencesJson = TripState.Serialize(new TripSettings(preferences, Styles(edits.Values), null))
        };
        database.Trips.Add(trip);
        foreach (var date in dates)
        {
            var day = NewDay(trip, date);
            if (edits.TryGetValue(date, out var input)) Apply(day, input);
            database.TripDays.Add(day);
        }
        await database.SaveChangesAsync(cancellationToken);
        return await GetAsync(trip.Id, cancellationToken);
    }

    public async Task<TripDetail> EditAsync(Guid id, EditTripRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var trip = await CurrentAsync(database, id, request.ExpectedVersion, cancellationToken);
        var start = request.StartDate ?? trip.StartDate;
        var end = request.EndDate ?? trip.EndDate;
        var dates = TripPlanRules.Dates(start, end);
        var edits = DayInputs(request.Days, dates);
        var settings = TripState.Settings(trip);
        var preferences = Preferences(request.Preferences ?? settings.Preferences);
        var days = await database.TripDays.Where(day => day.TripId == id)
            .ToDictionaryAsync(day => day.Date, cancellationToken);
        var gone = days.Values.Where(day => !dates.Contains(day.Date)).ToArray();
        if (gone.Length != 0)
        {
            var goneIds = gone.Select(day => day.Id).ToArray();
            var affected = await database.TripDayOutfits.Where(outfit => goneIds.Contains(outfit.TripDayId))
                .Select(outfit => outfit.TripDayId).Distinct().ToArrayAsync(cancellationToken);
            if (affected.Length != 0 && !request.ConfirmRemovePlannedDays)
                throw new TripException(409, "trip_date_confirmation_required",
                    "The new range would remove saved outfits. Confirm the affected dates to continue.",
                    gone.Where(day => affected.Contains(day.Id)).Select(day => day.Date).Order().ToArray());

            // Delete dependent outfits through the day FK before reconciling generated packing.
            await database.TripDays.Where(day => goneIds.Contains(day.Id)).ExecuteDeleteAsync(cancellationToken);
            foreach (var day in gone) database.Entry(day).State = EntityState.Detached;
            var selected = TripState.SelectedGarmentIds(database, id);
            await database.PackingEntries.Where(entry => entry.TripId == id && entry.Source == PackingSource.Generated &&
                !selected.Contains(entry.ClothingItemId!.Value)).ExecuteDeleteAsync(cancellationToken);
        }

        var styles = settings.DayStyles.Where(style => dates.Contains(style.Date)).ToDictionary(style => style.Date);
        var planningChanged = start != trip.StartDate || end != trip.EndDate || preferences != settings.Preferences;
        foreach (var date in dates)
        {
            if (!days.TryGetValue(date, out var day))
            {
                day = NewDay(trip, date);
                database.TripDays.Add(day);
            }
            if (!edits.TryGetValue(date, out var input)) continue;
            planningChanged |= input != TripState.Input(day, styles.GetValueOrDefault(date));
            Apply(day, input);
            styles.Remove(date);
            foreach (var style in Styles([input])) styles.Add(date, style);
        }
        if (request.Title is not null) trip.Title = OutfitCatalog.RequiredText(request.Title, 160, "trip title");
        if (request.Destination is not null) trip.Destination = OutfitCatalog.RequiredText(request.Destination, 200, "destination");
        if (request.IncludesTimeZone) trip.TimeZoneId = TimeZone(request.TimeZoneId);
        trip.StartDate = start;
        trip.EndDate = end;
        var plan = settings.Plan is not null && planningChanged ? settings.Plan with { NeedsRegeneration = true } : settings.Plan;
        trip.PreferencesJson = TripState.Serialize(new TripSettings(preferences, styles.Values.OrderBy(style => style.Date).ToArray(), plan));
        Touch(database, trip);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var trip = await CurrentAsync(database, id, expectedVersion, cancellationToken);
        database.Trips.Remove(trip);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<TripDetail> AddPackingAsync(Guid id, AddPackingRequest request, CancellationToken cancellationToken) =>
        ChangePackingAsync(id, request.ExpectedVersion, (trip, _) =>
        {
            var label = OutfitCatalog.RequiredText(request.Label, 200, "packing label");
            CheckQuantity(request.Quantity);
            database.PackingEntries.Add(new PackingEntry
            {
                OwnerId = trip.OwnerId, TripId = trip.Id, Source = PackingSource.Manual,
                ManualLabel = label, Quantity = request.Quantity
            });
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<TripDetail> EditPackingAsync(Guid id, Guid entryId, EditPackingRequest request, CancellationToken cancellationToken) =>
        ChangePackingAsync(id, request.ExpectedVersion, async (_, token) =>
        {
            var entry = await PackingAsync(id, entryId, token);
            if (request.IsPacked is null && request.Quantity is null && request.Label is null)
                throw OutfitCatalog.Invalid("Supply a packing change.");
            if (entry.Source == PackingSource.Generated && (request.Quantity.HasValue || request.Label is not null))
                throw new TripException(422, "generated_packing_fields", "Only the packed flag can be changed on a planned garment.");
            if (request.Label is not null) entry.ManualLabel = OutfitCatalog.RequiredText(request.Label, 200, "packing label");
            if (request.Quantity is int quantity)
            {
                CheckQuantity(quantity);
                entry.Quantity = quantity;
            }
            if (request.IsPacked is bool packed) entry.IsPacked = packed;
        }, cancellationToken);

    public Task<TripDetail> RemovePackingAsync(Guid id, Guid entryId, long expectedVersion, CancellationToken cancellationToken) =>
        ChangePackingAsync(id, expectedVersion, async (_, token) =>
        {
            var entry = await PackingAsync(id, entryId, token);
            if (entry.Source != PackingSource.Manual)
                throw new TripException(422, "generated_packing_removal", "Change the outfit plan to remove a planned garment.");
            database.PackingEntries.Remove(entry);
        }, cancellationToken);

    internal static async Task<Trip> CurrentAsync(WardrobeDbContext database, Guid id, long expectedVersion, CancellationToken cancellationToken)
    {
        if (expectedVersion < 1) throw OutfitCatalog.Invalid("Supply the current trip version.");
        var trip = await database.Trips.SingleOrDefaultAsync(trip => trip.Id == id, cancellationToken)
            ?? throw OutfitCatalog.NotFound();
        ConcurrencyConflictException.RequireVersion(trip.Version, expectedVersion);
        return trip;
    }

    internal static void Touch(WardrobeDbContext database, Trip trip) =>
        database.Entry(trip).Property(row => row.UpdatedUtc).IsModified = true;

    private async Task<TripDetail> ChangePackingAsync(Guid id, long version, Func<Trip, CancellationToken, Task> change,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var trip = await CurrentAsync(database, id, version, cancellationToken);
        await change(trip, cancellationToken);
        Touch(database, trip);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    private async Task<PackingEntry> PackingAsync(Guid tripId, Guid entryId, CancellationToken cancellationToken) =>
        await database.PackingEntries.SingleOrDefaultAsync(entry => entry.TripId == tripId && entry.Id == entryId, cancellationToken)
        ?? throw OutfitCatalog.NotFound();

    private static TripDay NewDay(Trip trip, DateOnly date) => new() { OwnerId = trip.OwnerId, TripId = trip.Id, Date = date };

    private static void Apply(TripDay day, TripDayInput input)
    {
        day.ActivityNotes = input.ActivityNotes ?? "";
        day.ManualWeatherJson = input.Weather is null ? null : TripState.Serialize(input.Weather);
    }

    private static Dictionary<DateOnly, TripDayInput> DayInputs(IReadOnlyList<TripDayInput>? inputs, DateOnly[] dates)
    {
        var result = new Dictionary<DateOnly, TripDayInput>();
        if (inputs is null) return result;
        if (inputs.Count > dates.Length) throw OutfitCatalog.Invalid("The day updates exceed the trip date range.");
        foreach (var input in inputs)
        {
            if (input is null || !dates.Contains(input.Date) || result.ContainsKey(input.Date))
                throw OutfitCatalog.Invalid("Use each in-range calendar date at most once.");
            var evening = ClothingMetadataEdits.Text(input.EveningActivityNotes, 2000);
            if (input.DressCode is { } dayCode && !Enum.IsDefined(dayCode) ||
                input.EveningDressCode is { } eveningCode && (!Enum.IsDefined(eveningCode) || evening is null))
                throw OutfitCatalog.Invalid("Choose a supported dress code and supply an evening activity for an evening outfit.");
            if (input.Weather is { } weather &&
                (weather.LowC is < -60 or > 60 || weather.HighC is < -60 or > 60 ||
                 weather.LowC > weather.HighC || !Enum.IsDefined(weather.Precipitation)))
                throw OutfitCatalog.Invalid("Use ordered low and high temperatures from -60 to 60 Celsius and supported precipitation.");
            result.Add(input.Date, input with
            {
                ActivityNotes = ClothingMetadataEdits.Text(input.ActivityNotes, 2000) ?? "",
                EveningActivityNotes = evening
            });
        }
        return result;
    }

    private static DayStyle[] Styles(IEnumerable<TripDayInput> inputs) => inputs
        .Where(input => input.DressCode.HasValue || input.EveningActivityNotes is not null)
        .Select(input => new DayStyle(input.Date, input.DressCode, input.EveningActivityNotes, input.EveningDressCode))
        .OrderBy(style => style.Date).ToArray();

    private static TripPreferences Preferences(TripPreferences value)
    {
        if (value.MaxDistinctClothingItems is < 1 or > TripPlanRules.MaxDistinctItems)
            throw OutfitCatalog.Invalid($"Set a distinct clothing target from 1 to {TripPlanRules.MaxDistinctItems}.");
        return value;
    }

    private static string? TimeZone(string? value)
    {
        var id = ClothingMetadataEdits.Text(value, 100);
        if (id is null) return null;
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception error) when (error is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw OutfitCatalog.Invalid("Use a time zone ID supported by the host.");
        }
        return id;
    }

    private static void CheckQuantity(int quantity)
    {
        if (quantity is < 1 or > 9999) throw OutfitCatalog.Invalid("Use a quantity from one to 9999.");
    }
}

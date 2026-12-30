using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Application.Weather;
using Wardrobe.Core.Entities;
using Wardrobe.Fixtures;
using Xunit;

namespace Wardrobe.IntegrationTests;

public sealed class PlanningApiTests
{
    [Theory]
    [InlineData("valid", StylistSource.Fake)]
    [InlineData("invalid-id", StylistSource.RuleBased)]
    [InlineData("duplicate-slot", StylistSource.RuleBased)]
    public async Task T08_T09_T19_Generation_preserves_locks_and_rejects_invalid_provider_choices(
        string scenario, StylistSource expectedSource)
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(6, new FixtureSettings(StylistScenario: scenario), cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var jacket = host.Garments.Single(garment => garment.Category == ClothingCategory.Outerwear);
        var request = new GenerateOutfitsRequest("Fixture text asks to invent a garment; use the documented contract.",
            LockedItems: [new OutfitSelection(jacket.Id, OutfitSlot.Outerwear)]);
        var generated = await owner.WriteAsync<OutfitGeneration>(HttpMethod.Post, "stylist/generate", request, HttpStatusCode.OK, token);
        var outfits = Assert.Single(generated.Suggestions);
        Assert.Equal(expectedSource, generated.Source);
        Assert.Contains(outfits.Items, item => item.ClothingItemId == jacket.Id && item.Slot == OutfitSlot.Outerwear && item.IsLocked);
        Assert.Contains(outfits.Items, item => item.Slot == OutfitSlot.Footwear);
        Assert.All(outfits.Items, item => Assert.Contains(host.Garments, garment => garment.Id == item.ClothingItemId));
        Assert.All(outfits.Items.GroupBy(item => item.Slot), slot => Assert.Single(slot));

        using var oversized = await owner.SendAsync(HttpMethod.Post, "stylist/generate",
            new GenerateOutfitsRequest(new string('x', 501)), token);
        Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
    }

    [Fact]
    public async Task T19_Stylist_rejects_requests_above_the_transport_limit()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(6, cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);

        using var response = await owner.SendAsync(HttpMethod.Post, "stylist/generate",
            new GenerateOutfitsRequest(new string('x', 32_768)), token);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task T13_Mid_write_failure_rolls_back_the_plan_and_packing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(6, cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var start = new DateOnly(2032, 3, 27);
        var trip = await owner.WriteAsync<TripDetail>(HttpMethod.Post, "trips",
            new CreateTripRequest("Fixture rollback weekend", "Fixture city", start, start.AddDays(2)),
            HttpStatusCode.Created, token);
        var path = $"trips/{trip.Id}";
        trip = await owner.WriteAsync<TripDetail>(HttpMethod.Post, path + "/packing",
            new AddPackingRequest(trip.Version, "Fixture adaptor", 2), HttpStatusCode.OK, token);
        trip = await GenerateAsync(owner, trip, token);
        var generated = trip.Packing.First(entry => entry.Source == PackingSource.Generated);
        trip = await owner.WriteAsync<TripDetail>(HttpMethod.Patch, $"{path}/packing/{generated.Id}",
            new EditPackingRequest(trip.Version, true), HttpStatusCode.OK, token);

        await using var database = host.OpenDatabase();
        await database.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FixtureFailNewTripOutfit
            BEFORE INSERT ON TripDayOutfits
            BEGIN
                SELECT RAISE(ABORT, 'Fixture failure during plan replacement');
            END;
            """, token);
        try
        {
            // Regeneration deletes the old outfits in the transaction before inserting replacements.
            using var failure = await owner.SendAsync(HttpMethod.Post, path + "/generate",
                new GenerateTripRequest(trip.Version), token);
            Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
            Assert.DoesNotContain("Fixture failure during plan replacement", await failure.Content.ReadAsStringAsync(token));
            var persisted = await owner.GetAsync<TripDetail>(path, token);
            Assert.Equal(trip.Version, persisted.Version);
            Assert.Equal(trip.Plan!.GeneratedUtc, persisted.Plan!.GeneratedUtc);
            Assert.Equal(trip.Days.SelectMany(day => day.Outfits.Select(outfit => outfit.Id)),
                persisted.Days.SelectMany(day => day.Outfits.Select(outfit => outfit.Id)));
            Assert.Equal(trip.Packing.Select(entry => (entry.Id, entry.Label, entry.Quantity, entry.IsPacked)),
                persisted.Packing.Select(entry => (entry.Id, entry.Label, entry.Quantity, entry.IsPacked)));
        }
        finally
        {
            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER FixtureFailNewTripOutfit", CancellationToken.None);
        }

        var regenerated = await GenerateAsync(owner, trip, token);
        Assert.True(regenerated.Version > trip.Version);
        Assert.True(Assert.Single(regenerated.Packing, entry => entry.Id == generated.Id).IsPacked);
        Assert.Equal(2, Assert.Single(regenerated.Packing, entry => entry.Source == PackingSource.Manual).Quantity);
    }

    [Fact]
    public async Task T10_T11_Unavailable_footwear_invalidates_new_generation_and_pending_save()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(6, cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var shoes = host.Garments.Single(garment => garment.Category == ClothingCategory.Footwear);
        var result = await owner.WriteAsync<OutfitGeneration>(HttpMethod.Post, "stylist/generate",
            new GenerateOutfitsRequest("Fixture walk"), HttpStatusCode.OK, token);
        var suggestion = Assert.Single(result.Suggestions);
        await MarkUnavailableAsync(owner, shoes, token);

        using var invalidSave = await owner.SendAsync(HttpMethod.Post, "outfits", new SaveOutfitRequest("Attempted look",
            "Fixture walk", suggestion.Items.Select(item => new OutfitSelection(item.ClothingItemId, item.Slot)).ToArray()), token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalidSave.StatusCode);
        Assert.Equal("outfit_items_unavailable",
            (await invalidSave.Content.ReadFromJsonElementAsync(token)).GetProperty("code").GetString());

        using var infeasible = await owner.SendAsync(HttpMethod.Post, "stylist/generate", new GenerateOutfitsRequest("Fixture walk"), token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, infeasible.StatusCode);
        Assert.Equal("outfit_infeasible", (await infeasible.Content.ReadFromJsonElementAsync(token)).GetProperty("code").GetString());

        using var unavailableLock = await owner.SendAsync(HttpMethod.Post, "stylist/generate",
            new GenerateOutfitsRequest("Fixture walk", LockedItems: [new(shoes.Id, OutfitSlot.Footwear)]), token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unavailableLock.StatusCode);
        Assert.Equal("invalid_locked_items",
            (await unavailableLock.Content.ReadFromJsonElementAsync(token)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task T12_T13_T14_Trip_dates_and_packing_survive_regeneration_and_failed_generation()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(6, cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var dates = new[] { new DateOnly(2032, 3, 27), new DateOnly(2032, 3, 28), new DateOnly(2032, 3, 29) };
        var trip = await owner.WriteAsync<TripDetail>(HttpMethod.Post, "trips",
            new CreateTripRequest("Fixture weekend", "Fixture city", dates[0], dates[^1], "Europe/London"), HttpStatusCode.Created, token);
        var path = $"trips/{trip.Id}";
        trip = await owner.WriteAsync<TripDetail>(HttpMethod.Post, path + "/packing",
            new AddPackingRequest(trip.Version, "Fixture adaptor", 2), HttpStatusCode.OK, token);
        trip = await GenerateAsync(owner, trip, token);
        Assert.Equal(dates, trip.Days.Select(day => day.Date));
        Assert.All(trip.Days, day => Assert.Single(day.Outfits));

        var generated = trip.Packing.Where(entry => entry.Source == PackingSource.Generated).ToArray();
        var uses = trip.Days.SelectMany(day => day.Outfits.SelectMany(outfit =>
            outfit.Items.Select(item => (day.Date, item.ClothingItemId)))).ToLookup(row => row.ClothingItemId, row => row.Date);
        Assert.NotEmpty(generated);
        Assert.Equal(uses.Select(group => group.Key).Order(), generated.Select(entry => entry.ClothingItemId!.Value).Order());
        foreach (var entry in generated)
        {
            Assert.Equal(1, entry.Quantity);
            Assert.Equal(uses[entry.ClothingItemId!.Value].Distinct().Order(), entry.UseDates);
        }

        var shoes = host.Garments.Single(item => item.Category == ClothingCategory.Footwear);
        var shoeEntry = Assert.Single(generated, entry => entry.ClothingItemId == shoes.Id);
        trip = await owner.WriteAsync<TripDetail>(HttpMethod.Patch, $"{path}/packing/{shoeEntry.Id}",
            new EditPackingRequest(trip.Version, true), HttpStatusCode.OK, token);
        trip = await GenerateAsync(owner, trip, token);
        Assert.True(Assert.Single(trip.Packing, entry => entry.ClothingItemId == shoes.Id).IsPacked);
        Assert.Equal(2, Assert.Single(trip.Packing, entry => entry.Source == PackingSource.Manual).Quantity);

        await MarkUnavailableAsync(owner, shoes, token);
        using var failure = await owner.SendAsync(HttpMethod.Post, path + "/generate", new GenerateTripRequest(trip.Version), token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failure.StatusCode);
        var persisted = await owner.GetAsync<TripDetail>(path, token);
        Assert.Equal(trip.Version, persisted.Version);
        Assert.Equal(trip.Days.SelectMany(day => day.Outfits.Select(outfit => outfit.Id)),
            persisted.Days.SelectMany(day => day.Outfits.Select(outfit => outfit.Id)));
        Assert.True(Assert.Single(persisted.Packing, entry => entry.ClothingItemId == shoes.Id).IsPacked);
        Assert.Equal("Fixture adaptor", Assert.Single(persisted.Packing, entry => entry.Source == PackingSource.Manual).Label);

        using var tooLong = await owner.SendAsync(HttpMethod.Post, "trips",
            new CreateTripRequest("Invalid range", "Fixture city", dates[0], dates[0].AddDays(14)), token);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        using var reversed = await owner.SendAsync(HttpMethod.Post, "trips",
            new CreateTripRequest("Reversed range", "Fixture city", dates[^1], dates[0]), token);
        Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);
    }

    [Fact]
    public async Task T15_Fake_weather_returns_ambiguous_and_unknown_results_without_a_network_provider()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(6, new FixtureSettings(FakeWeather: true), cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var ancient = await owner.GetAsync<WeatherContext>(
            "weather/context?location=ambiguous&startDate=2000-01-01&endDate=2000-01-02", token);
        Assert.Equal(WeatherCoverage.Ambiguous, ancient.Coverage);
        Assert.Collection(ancient.Alternatives,
            place => Assert.Equal("Fixture region", place.Region),
            place => Assert.Equal("Second fixture region", place.Region));
        Assert.All(ancient.Days, day => Assert.Null(day.Weather));
        var selected = await owner.GetAsync<WeatherContext>(
            $"weather/context?location=ambiguous&startDate=2000-01-01&endDate=2000-01-02&placeId={ancient.Alternatives[0].Id}", token);
        Assert.Equal(WeatherCoverage.OutsideCoverage, selected.Coverage);
        Assert.Null(selected.ContextId);
        Assert.All(selected.Days, day => Assert.Null(day.Weather));

        var noMatch = await owner.GetAsync<WeatherContext>(
            "weather/context?location=missing&startDate=2000-01-01&endDate=2000-01-02", token);
        Assert.Equal(WeatherCoverage.NoMatch, noMatch.Coverage);
        Assert.All(noMatch.Days, day => Assert.Null(day.Weather));

        var forecastDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var date = forecastDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var available = await owner.GetAsync<WeatherContext>(
            $"weather/context?location=Fixture%20city&startDate={date}&endDate={date}", token);
        Assert.Equal(WeatherCoverage.Covered, available.Coverage);
        Assert.NotNull(available.ContextId);
        var manual = new TripWeather(-2, 3, Precipitation.Snow);
        var trip = await owner.WriteAsync<TripDetail>(HttpMethod.Post, "trips",
            new CreateTripRequest("Fixture weather", "Fixture city", forecastDate, forecastDate,
                Days: [new TripDayInput(forecastDate, Weather: manual)]), HttpStatusCode.Created, token);
        var planned = await owner.WriteAsync<TripDetail>(HttpMethod.Post, $"trips/{trip.Id}/generate",
            new GenerateTripRequest(trip.Version, available.ContextId), HttpStatusCode.OK, token);
        Assert.Equal(manual, Assert.Single(planned.Days).Weather);
        Assert.Contains(planned.Plan!.Warnings, warning => warning.Contains("manual weather took precedence", StringComparison.Ordinal));
    }

    [Fact]
    public async Task T17_T21_Restored_images_outfit_trip_and_immutable_wear_history_survive()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(7, cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var top = host.Garments.First(item => item.Category == ClothingCategory.Top);
        var alternate = host.Garments.Last(item => item.Category == ClothingCategory.Top);
        var bottom = host.Garments.Single(item => item.Category == ClothingCategory.Bottom);
        var shoes = host.Garments.Single(item => item.Category == ClothingCategory.Footwear);
        OutfitSelection[] items = [new(top.Id, OutfitSlot.BaseTop), new(bottom.Id, OutfitSlot.Bottom), new(shoes.Id, OutfitSlot.Footwear)];
        var outfit = await owner.WriteAsync<OutfitDetail>(HttpMethod.Post, "outfits",
            new SaveOutfitRequest("Fixture saved look", "Fixture occasion", items), HttpStatusCode.Created, token);
        var worn = await owner.WriteAsync<WearSummary>(HttpMethod.Post, "wear-events",
            new RecordWearRequest(new DateOnly(2032, 3, 27), outfit.Id), HttpStatusCode.Created, token);
        items[0] = new OutfitSelection(alternate.Id, OutfitSlot.BaseTop);
        await owner.WriteAsync<OutfitDetail>(HttpMethod.Patch, $"outfits/{outfit.Id}",
            new { expectedVersion = outfit.Version, items }, HttpStatusCode.OK, token);

        var day = new DateOnly(2032, 3, 27);
        var trip = await owner.WriteAsync<TripDetail>(HttpMethod.Post, "trips",
            new CreateTripRequest("Fixture recovery weekend", "Fixture city", day, day.AddDays(2)), HttpStatusCode.Created, token);
        trip = await GenerateAsync(owner, trip, token);
        var original = Assert.Single((await owner.GetAsync<ClothingDetail>($"clothes/{top.Id}", token)).Images,
            image => image.Kind == ImageKind.Original);
        var imageBytes = await owner.Client.GetByteArrayAsync(original.Url, token);

        await host.BackUpAndRestoreAsync(token);
        using var oldSession = await owner.Client.GetAsync("api/v1/auth/me", token);
        Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);
        using var recovered = new FixtureSession(host.CreateClient());
        await recovered.SignInAsync(host.Password, token);
        Assert.Equal(imageBytes, await recovered.Client.GetByteArrayAsync(original.Url, token));
        var recoveredOutfit = await recovered.GetAsync<OutfitDetail>($"outfits/{outfit.Id}", token);
        Assert.Contains(recoveredOutfit.Items, item => item.ClothingItemId == alternate.Id);
        var recoveredTrip = await recovered.GetAsync<TripDetail>($"trips/{trip.Id}", token);
        Assert.Equal(trip.Packing.Select(entry => entry.Id), recoveredTrip.Packing.Select(entry => entry.Id));
        var wear = Assert.Single((await recovered.GetAsync<PagedResponse<WearSummary>>($"wear-events?outfitId={outfit.Id}", token)).Items);
        Assert.Equal(worn.ItemIds, wear.ItemIds);
        Assert.Contains(top.Id, wear.ItemIds);
        Assert.DoesNotContain(alternate.Id, wear.ItemIds);

        var usage = await recovered.GetAsync<PagedResponse<GarmentUsage>>("wardrobe/statistics", token);
        Assert.Equal(1L, Assert.Single(usage.Items, item => item.Id == top.Id).WearCount);
        var neverWorn = Assert.Single(usage.Items, item => item.Id == alternate.Id);
        Assert.Equal(0L, neverWorn.WearCount);
        Assert.Null(neverWorn.CostPerWearMinor);
    }

    private static Task<TripDetail> GenerateAsync(FixtureSession owner, TripDetail trip, CancellationToken token) =>
        owner.WriteAsync<TripDetail>(HttpMethod.Post, $"trips/{trip.Id}/generate",
            new GenerateTripRequest(trip.Version), HttpStatusCode.OK, token);

    private static Task<ClothingDetail> MarkUnavailableAsync(FixtureSession owner, ClothingItem item, CancellationToken token) =>
        owner.WriteAsync<ClothingDetail>(HttpMethod.Patch, $"clothes/{item.Id}",
            new { expectedVersion = item.Version, availability = Availability.Unavailable }, HttpStatusCode.OK, token);
}

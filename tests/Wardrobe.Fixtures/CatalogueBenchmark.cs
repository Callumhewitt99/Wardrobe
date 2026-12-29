using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Fixtures;

internal static class CatalogueBenchmark
{
    private const int CatalogueSize = 300;
    private const int Warmups = 5;
    private const int SampleCount = 40;
    private const string FirstPage = "clothes?page=1&pageSize=24";

    internal static async Task RunAsync(CancellationToken token)
    {
        var jpeg = SyntheticWardrobe.BenchmarkJpeg(token);
        await using var host = await FixtureHost.StartAsync(CatalogueSize, new FixtureSettings(FakeAi: false),
            cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        for (var index = 0; index < Warmups; index++)
        {
            var page = await owner.GetAsync<PagedResponse<ClothingSummary>>(FirstPage, token);
            if (page.TotalCount != CatalogueSize || page.Items.Count != 24)
                throw new InvalidOperationException("The catalogue workload was not seeded as expected.");
        }

        var samples = new double[SampleCount];
        for (var index = 0; index < samples.Length; index++)
        {
            var start = Stopwatch.GetTimestamp();
            using var page = await owner.Client.GetAsync("api/v1/" + FirstPage, token);
            samples[index] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            FixtureSession.RequireStatus(page, HttpStatusCode.OK);
        }
        Array.Sort(samples);

        var uploadStarted = Stopwatch.GetTimestamp();
        using var response = await owner.UploadAsync(jpeg, "Synthetic benchmark JPEG", Guid.NewGuid(), token);
        var uploadMs = Stopwatch.GetElapsedTime(uploadStarted).TotalMilliseconds;
        var uploaded = await FixtureSession.ReadAsync<ClothingDetail>(response, HttpStatusCode.Created, token);

        var outfitStarted = Stopwatch.GetTimestamp();
        var outfits = await owner.WriteAsync<OutfitGeneration>(HttpMethod.Post, "stylist/generate",
            new GenerateOutfitsRequest("Synthetic benchmark"), HttpStatusCode.OK, token);
        var outfitMs = Stopwatch.GetElapsedTime(outfitStarted).TotalMilliseconds;

        var startDate = new DateOnly(2032, 4, 1);
        var trip = await owner.WriteAsync<TripDetail>(HttpMethod.Post, "trips",
            new CreateTripRequest("Benchmark trip", "Fixture city", startDate, startDate.AddDays(13)), HttpStatusCode.Created, token);
        var planStarted = Stopwatch.GetTimestamp();
        var plan = await owner.WriteAsync<TripDetail>(HttpMethod.Post, $"trips/{trip.Id}/generate",
            new GenerateTripRequest(trip.Version), HttpStatusCode.OK, token);
        var planMs = Stopwatch.GetElapsedTime(planStarted).TotalMilliseconds;

        var report = new
        {
            os = RuntimeInformation.OSDescription, architecture = RuntimeInformation.OSArchitecture.ToString(),
            runtime = RuntimeInformation.FrameworkDescription, logicalCpus = Environment.ProcessorCount,
            totalAvailableMemoryBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
            provider = "disabled", catalogueSize = CatalogueSize, pageSize = 24,
            catalogueFirstPage = new
            {
                warmups = Warmups, samples = SampleCount, imageRequests = 0,
                p50Ms = Percentile(samples, 0.50), p95Ms = Percentile(samples, 0.95), targetP95Ms = 500
            },
            upload = new
            {
                bytes = jpeg.Length, acknowledgementMs = uploadMs,
                jobs = uploaded.Jobs.Select(job => new { operation = job.Operation.ToString(), status = job.Status.ToString() })
            },
            outfit = new { durationMs = outfitMs, source = outfits.Source.ToString(), options = outfits.Suggestions.Count },
            trip = new { durationMs = planMs, days = plan.Days.Count, plannedOutfits = plan.Days.Sum(day => day.Outfits.Count) }
        };
        Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static double Percentile(double[] sorted, double percentile) =>
        Math.Round(sorted[(int)Math.Ceiling(sorted.Length * percentile) - 1], 2);
}

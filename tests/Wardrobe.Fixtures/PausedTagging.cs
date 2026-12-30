using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wardrobe.Application.Images;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Recognition;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Images;
using Wardrobe.Infrastructure.Jobs;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Providers;
using Wardrobe.Infrastructure.Recognition;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Fixtures;

/// <summary>A fixture-only worker that pauses the real job after the fake provider is entered.</summary>
public sealed class PausedTagging : IAsyncDisposable
{
    private readonly Process child;

    private PausedTagging(Process child, Guid jobId)
    {
        this.child = child;
        JobId = jobId;
    }

    public Guid JobId { get; }

    internal static async Task<PausedTagging> StartAsync(string dataRoot, Guid jobId, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(FixtureHost.FixtureAssembly());
        start.ArgumentList.Add("paused-tagging");
        start.ArgumentList.Add(dataRoot);
        start.ArgumentList.Add(jobId.ToString("D"));
        FixtureHost.RemoveAppEnvironment(start);

        var process = new Process { StartInfo = start };
        process.ErrorDataReceived += (_, _) => { };
        var started = false;
        try
        {
            started = process.Start();
            if (!started) throw new InvalidOperationException("Could not start the fixture job process.");
            process.BeginErrorReadLine();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(30));
            var ready = await process.StandardOutput.ReadLineAsync(deadline.Token);
            if (ready != "recognition-paused")
                throw new InvalidOperationException("The fixture did not pause inside the provider.");
            return new PausedTagging(process, jobId);
        }
        catch
        {
            try { if (started) await FixtureHost.StopProcessAsync(process); }
            finally { process.Dispose(); }
            throw;
        }
    }

    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        await child.StandardInput.WriteLineAsync("resume".AsMemory(), cancellationToken);
        await child.StandardInput.FlushAsync(cancellationToken);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        await child.WaitForExitAsync(deadline.Token);
        if (child.ExitCode != 0) throw new InvalidOperationException("The resumed fixture job did not complete.");
    }

    public Task CrashAsync() => FixtureHost.StopProcessAsync(child);

    public async ValueTask DisposeAsync()
    {
        try { await FixtureHost.StopProcessAsync(child); }
        finally { child.Dispose(); }
    }

    internal static async Task RunChildAsync(string root, Guid jobId, CancellationToken cancellationToken)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(root));
        var fixture = directory.Parent;
        if (directory.Name != "wardrobe" || fixture is null ||
            !fixture.Name.StartsWith("wardrobe-release-", StringComparison.Ordinal) ||
            !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetTempPath()), fixture.Parent?.FullName,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) ||
            !File.Exists(Path.Combine(fixture.FullName, "loopback.pfx")))
            throw new InvalidOperationException("The paused worker only accepts a disposable fixture root.");
        PrivateDataDirectory.RejectLinks(directory.FullName);

        var storage = new PrivateDataDirectory(root);
        storage.RequireDatabase();
        var options = FixtureHost.DatabaseOptions(root);
        await using var scheduler = FixtureHost.OpenDatabase(root, null);
        var pending = await scheduler.ProcessingJobs.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(cancellationToken);
        if (pending.Id != jobId || pending.Status != ProcessingStatus.Pending || pending.Operation != ProcessingOperation.Tagging)
            throw new InvalidOperationException("The fixture must contain only the scheduled tagging job.");

        var imaging = new WardrobeMediaOptions(15 * 1024 * 1024, 25_000_000, 2);
        var assets = new PrivateAssetStore(storage, imaging);
        var mask = new LocalMaskProcess(new LocalBackgroundRemovalOptions(null, null));
        using var pixels = new LocalImageProcessor(assets, imaging, mask);
        var modes = new LocalProviderModeCatalog(new ProviderModes(AiMode.Fake, BackgroundMode.Fake, WeatherMode.Manual));
        var background = new BackgroundRemoval(modes, mask, pixels);
        var visionOptions = new VisionOptions { Mode = AiMode.Fake };
        var vision = new PausingVision(new FakeClothingVisionProvider(visionOptions));
        var tagging = new ClothingTaggingExecutor(options, vision, pixels, assets, visionOptions, TimeProvider.System,
            NullLogger<ClothingTaggingExecutor>.Instance);
        var runner = new ClothingJobRunner(scheduler, options, storage, assets, pixels, background, tagging, imaging, TimeProvider.System);
        await runner.RunOneAsync(cancellationToken);
        await using var resultDatabase = FixtureHost.OpenDatabase(root, pending.OwnerId);
        var result = await resultDatabase.ProcessingJobs.SingleAsync(row => row.Id == jobId, cancellationToken);
        if (result.Status != ProcessingStatus.Succeeded)
            throw new InvalidOperationException("The fixture worker did not save the resumed fake result.");
    }

    private sealed class PausingVision(FakeClothingVisionProvider fake) : IClothingVisionProvider
    {
        public VisionProviderStatus Status => fake.Status;

        public async Task<VisionProposal> AnalyseAsync(GarmentImageInput image, CancellationToken cancellationToken)
        {
            await Console.Out.WriteLineAsync("recognition-paused");
            await Console.Out.FlushAsync(cancellationToken);
            if (await Console.In.ReadLineAsync(cancellationToken) != "resume")
                throw new OperationCanceledException("The fixture controller closed the worker input.");
            return await fake.AnalyseAsync(image, cancellationToken);
        }
    }
}

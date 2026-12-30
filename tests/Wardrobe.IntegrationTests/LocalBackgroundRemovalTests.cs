using System.Net;
using SkiaSharp;
using Wardrobe.Application.Images;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Fixtures;
using Xunit;

namespace Wardrobe.IntegrationTests;

public sealed class LocalBackgroundRemovalTests
{
    [Fact]
    public async Task WR04_Missing_local_runtime_keeps_the_original_and_manual_review_available()
    {
        var token = TestContext.Current.CancellationToken;
        var missing = Path.Combine(Path.GetTempPath(), $"wardrobe-missing-runtime-{Guid.NewGuid():N}");
        var local = new LocalBackgroundFixture(Path.Combine(missing, "python"), Path.Combine(missing, "u2netp.onnx"));
        await using var host = await FixtureHost.StartAsync(settings: new FixtureSettings(FakeAi: false, LocalBackground: local),
            cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);

        var status = await owner.GetAsync<BackgroundRemovalStatus>("clothes/background-removal/status", token);
        Assert.False(status.IsAvailable);
        Assert.Equal(LocalBackgroundRemovalOptions.ConfigurationRequiredCode, status.UnavailableCode);
        using var response = await owner.UploadAsync(SyntheticWardrobe.Png(), "Local availability fixture", Guid.NewGuid(), token);
        var item = await FixtureSession.ReadAsync<ClothingDetail>(response, HttpStatusCode.Created, token);
        var removal = await owner.WaitForJobAsync(item.Id, ProcessingOperation.BackgroundRemoval, token);
        Assert.Equal(ProcessingStatus.Failed, removal.Status);
        Assert.Equal(status.UnavailableCode, removal.ErrorCode);
        Assert.Equal(ProcessingStatus.Succeeded, (await owner.WaitForJobAsync(item.Id, ProcessingOperation.Thumbnail, token)).Status);
        var saved = await owner.WriteAsync<ClothingDetail>(HttpMethod.Post, $"clothes/{item.Id}/approve",
            new { expectedVersion = item.Version, name = "Manual local fixture", category = ClothingCategory.Top },
            HttpStatusCode.OK, token);
        Assert.Equal(ReviewState.Ready, saved.ReviewState);
        Assert.DoesNotContain(saved.Images, image => image.Kind == ImageKind.Processed);
        var original = Assert.Single(saved.Images, image => image.Kind == ImageKind.Original);
        Assert.NotEmpty(await owner.Client.GetByteArrayAsync(original.Url, token));
    }

    [Fact]
    public async Task WR04_Local_model_produces_transparency_and_preserves_the_original()
    {
        Assert.SkipUnless(string.Equals(Environment.GetEnvironmentVariable("WARDROBE_TEST_ENABLE_LOCAL_BACKGROUND"), "true",
            StringComparison.OrdinalIgnoreCase), "Set WARDROBE_TEST_ENABLE_LOCAL_BACKGROUND=true to exercise the installed local model.");
        var local = new LocalBackgroundFixture(RequireInstalledFile("WARDROBE_TEST_BACKGROUND_PYTHON"),
            RequireInstalledFile("WARDROBE_TEST_BACKGROUND_MODEL"));
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(settings: new FixtureSettings(FakeAi: false, LocalBackground: local),
            cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        Assert.True((await owner.GetAsync<BackgroundRemovalStatus>("clothes/background-removal/status", token)).IsAvailable);

        using var response = await owner.UploadAsync(SyntheticWardrobe.SegmentationPng(), "Local mask fixture", Guid.NewGuid(), token);
        var item = await FixtureSession.ReadAsync<ClothingDetail>(response, HttpStatusCode.Created, token);
        var original = Assert.Single(item.Images, image => image.Kind == ImageKind.Original);
        var originalBytes = await owner.Client.GetByteArrayAsync(original.Url, token);
        var result = await owner.WaitForJobAsync(item.Id, ProcessingOperation.BackgroundRemoval, token, TimeSpan.FromSeconds(75));
        Assert.True(result.Status == ProcessingStatus.Succeeded, $"Local removal ended with {result.Status}: {result.ErrorCode}.");
        Assert.Equal(ProcessingStatus.Succeeded, (await owner.WaitForJobAsync(item.Id, ProcessingOperation.Thumbnail, token)).Status);
        var saved = await owner.GetAsync<ClothingDetail>($"clothes/{item.Id}", token);
        var processed = Assert.Single(saved.Images, image => image.Kind == ImageKind.Processed);
        Assert.Equal("image/png", processed.MimeType);
        Assert.Equal((original.Width, original.Height), (processed.Width, processed.Height));
        Assert.Equal(original, Assert.Single(saved.Images, image => image.Kind == ImageKind.Original));
        Assert.Equal(originalBytes, await owner.Client.GetByteArrayAsync(original.Url, token));

        using var source = SKBitmap.Decode(originalBytes);
        using var output = SKBitmap.Decode(await owner.Client.GetByteArrayAsync(processed.Url, token));
        Assert.NotNull(source);
        Assert.NotNull(output);
        Assert.Equal((source.Width, source.Height), (output.Width, output.Height));
        Assert.Equal(byte.MaxValue, source.GetPixel(0, 0).Alpha);
        Assert.InRange(output.GetPixel(0, 0).Alpha, 0, 24);
        var before = source.GetPixel(source.Width / 2, source.Height * 9 / 16);
        var after = output.GetPixel(source.Width / 2, source.Height * 9 / 16);
        Assert.InRange(after.Alpha, 240, 255);
        Assert.InRange(Math.Abs(before.Red - after.Red), 0, 5);
        Assert.InRange(Math.Abs(before.Green - after.Green), 0, 5);
        Assert.InRange(Math.Abs(before.Blue - after.Blue), 0, 5);
    }

    private static string RequireInstalledFile(string variable)
    {
        var path = Environment.GetEnvironmentVariable(variable);
        Assert.True(path is not null && Path.IsPathFullyQualified(path) && File.Exists(path),
            $"Set {variable} to an absolute path to an installed file.");
        return path!;
    }
}

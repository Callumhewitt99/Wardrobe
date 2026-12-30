using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Fixtures;
using Xunit;

namespace Wardrobe.IntegrationTests;

public sealed class WardrobeApiTests
{
    [Fact]
    public async Task T01_T22_Owner_session_and_csrf_protect_clothes_and_private_images()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(1, cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var garment = host.Garments[0];
        var detail = await owner.GetAsync<ClothingDetail>($"clothes/{garment.Id}", token);
        var image = Assert.Single(detail.Images, image => image.Kind == ImageKind.Original);
        using var guest = host.CreateClient();
        using var signedOutList = await guest.GetAsync("api/v1/clothes", token);
        using var signedOutImage = await guest.GetAsync(image.Url, token);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOutList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOutImage.StatusCode);
        Assert.DoesNotContain(host.DataRoot, await signedOutImage.Content.ReadAsStringAsync(token));

        using var csrfRejected = await owner.SendAsync(HttpMethod.Patch, $"clothes/{garment.Id}",
            new { expectedVersion = detail.Version, name = "Rejected edit" }, token, withCsrf: false);
        Assert.Equal(HttpStatusCode.Forbidden, csrfRejected.StatusCode);
        Assert.Equal("csrf_invalid", (await csrfRejected.Content.ReadFromJsonElementAsync(token)).GetProperty("code").GetString());

        using var missing = await owner.Client.GetAsync($"api/v1/images/{Guid.NewGuid()}", token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var missingItem = await owner.Client.GetAsync($"api/v1/clothes/{Guid.NewGuid()}", token);
        Assert.Equal(HttpStatusCode.NotFound, missingItem.StatusCode);
        using var allowed = await owner.Client.GetAsync(image.Url, token);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.True(allowed.Headers.CacheControl?.NoStore == true);
        Assert.Equal("image/png", allowed.Content.Headers.ContentType?.MediaType);

        using var logout = await owner.SendAsync(HttpMethod.Post, "auth/logout", new { }, token);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var afterLogout = await owner.Client.GetAsync(image.Url, token);
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);

        await using var outsideOwner = host.OpenDatabaseAs(Guid.NewGuid());
        Assert.False(await outsideOwner.ClothingItems.AnyAsync(row => row.Id == garment.Id, token));
        Assert.False(await outsideOwner.ClothingImages.AnyAsync(row => row.Id == image.Id, token));
    }

    [Theory]
    [InlineData("jpg", 64, 96)]
    [InlineData("png", 96, 64)]
    [InlineData("webp", 96, 64)]
    [InlineData("scaled-png", 768, 512)]
    public async Task T02_Uploads_sanitise_supported_images_and_publish_thumbnails(string format, int width, int height)
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(settings: new FixtureSettings(FakeAi: false), cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var bytes = format switch
        {
            "jpg" => SyntheticWardrobe.RotatedJpeg(),
            "png" => SyntheticWardrobe.Png(),
            "scaled-png" => SyntheticWardrobe.SegmentationPng(),
            _ => SyntheticWardrobe.WebP()
        };
        using var response = await owner.UploadAsync(bytes, $"Synthetic {format}", Guid.NewGuid(), token);
        var uploaded = await FixtureSession.ReadAsync<ClothingDetail>(response, HttpStatusCode.Created, token);
        Assert.Equal(ReviewState.Draft, uploaded.ReviewState);
        Assert.Equal(ProcessingStatus.Succeeded, (await owner.WaitForJobAsync(uploaded.Id, ProcessingOperation.Thumbnail, token)).Status);
        var saved = await owner.GetAsync<ClothingDetail>($"clothes/{uploaded.Id}", token);
        foreach (var kind in new[] { ImageKind.Original, ImageKind.Thumbnail })
        {
            var image = Assert.Single(saved.Images, image => image.Kind == kind);
            var dimensions = kind == ImageKind.Thumbnail && format == "scaled-png" ? (480, 320) : (width, height);
            Assert.Equal(dimensions, (image.Width, image.Height));
            Assert.Equal("image/png", image.MimeType);
            Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(await owner.Client.GetByteArrayAsync(image.Url, token)));
        }
    }

    [Fact]
    public async Task T02_T03_Invalid_and_replayed_uploads_do_not_duplicate_garments()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);

        using var wrongFormat = await owner.UploadAsync([1, 2, 3], "Unsupported", Guid.NewGuid(), token);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongFormat.StatusCode);
        byte[] truncatedPng = SyntheticWardrobe.Png()[..24];
        using var damaged = await owner.UploadAsync(truncatedPng, "Damaged", Guid.NewGuid(), token);
        Assert.Equal(HttpStatusCode.BadRequest, damaged.StatusCode);
        using var dimensions = await owner.UploadAsync(SyntheticWardrobe.OversizePng(), "Oversized dimensions", Guid.NewGuid(), token);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, dimensions.StatusCode);

        var key = Guid.NewGuid();
        var bytes = SyntheticWardrobe.Png();
        using var first = await owner.UploadAsync(bytes, "Synthetic replay", key, token);
        var created = await FixtureSession.ReadAsync<ClothingDetail>(first, HttpStatusCode.Created, token);
        using var replay = await owner.UploadAsync(bytes, "Synthetic replay", key, token);
        Assert.Equal(created.Id, (await FixtureSession.ReadAsync<ClothingDetail>(replay, HttpStatusCode.Created, token)).Id);
        using var changed = await owner.UploadAsync(SyntheticWardrobe.Png(secondColour: true), "Synthetic replay", key, token);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Single((await owner.GetAsync<PagedResponse<ClothingSummary>>("clothes", token)).Items);
        Assert.Equal(ProcessingStatus.Succeeded, (await owner.WaitForJobAsync(created.Id, ProcessingOperation.Thumbnail, token)).Status);
        await using var database = host.OpenDatabase();
        var images = await database.ClothingImages.AsNoTracking().ToListAsync(token);
        Assert.Single(images, image => image.ItemId == created.Id && image.Kind == ImageKind.Original);
        Assert.Single(images, image => image.ItemId == created.Id && image.Kind == ImageKind.Thumbnail);
        Assert.Equal(images.Select(image => Path.GetFileName(image.StorageKey)).Distinct().Order(),
            Directory.EnumerateFiles(Path.Combine(host.DataRoot, "objects")).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task T09_Recognition_rejects_an_unknown_category_without_creating_a_suggestion()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(settings: new FixtureSettings(VisionScenario: "invalid"),
            cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        using var response = await owner.UploadAsync(SyntheticWardrobe.Png(), "Invalid category fixture", Guid.NewGuid(), token);
        var garment = await FixtureSession.ReadAsync<ClothingDetail>(response, HttpStatusCode.Created, token);

        var job = await owner.WaitForJobAsync(garment.Id, ProcessingOperation.Tagging, token);
        Assert.Equal(ProcessingStatus.Failed, job.Status);
        Assert.Equal("vision_response_invalid", job.ErrorCode);
        Assert.Equal(1, job.AttemptCount);
        var saved = await owner.GetAsync<ClothingDetail>($"clothes/{garment.Id}", token);
        Assert.Equal(garment.Category, saved.Category);
        Assert.Empty(saved.Suggestions);
    }

    [Fact]
    public async Task T04_Fake_timeout_reaches_retry_limit_and_original_remains_reviewable()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(settings: new FixtureSettings(VisionScenario: "timeout"), cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        using var response = await owner.UploadAsync(SyntheticWardrobe.Png(), "Timeout fixture", Guid.NewGuid(), token);
        var item = await FixtureSession.ReadAsync<ClothingDetail>(response, HttpStatusCode.Created, token);

        var tagging = await owner.WaitForJobAsync(item.Id, ProcessingOperation.Tagging, token);
        Assert.Equal(ProcessingStatus.Failed, tagging.Status);
        Assert.Equal("fake_vision_timeout", tagging.ErrorCode);
        Assert.Equal(2, tagging.AttemptCount);
        var background = Assert.Single(item.Jobs, job => job.Operation == ProcessingOperation.BackgroundRemoval);
        Assert.Equal(ProcessingStatus.Failed, background.Status);
        var saved = await owner.WriteAsync<ClothingDetail>(HttpMethod.Post, $"clothes/{item.Id}/approve",
            new { expectedVersion = item.Version, name = "Manually reviewed", category = ClothingCategory.Top }, HttpStatusCode.OK, token);
        Assert.Equal(ReviewState.Ready, saved.ReviewState);
        var original = Assert.Single(saved.Images, image => image.Kind == ImageKind.Original);
        using var originalResponse = await owner.Client.GetAsync(original.Url, token);
        Assert.Equal(HttpStatusCode.OK, originalResponse.StatusCode);
    }

    [Fact]
    public async Task T05_T06_Expired_jobs_recover_without_duplicate_images_or_overwriting_owner_fields()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(1, cancellationToken: token);
        var garment = host.Garments[0];
        await host.StopAsync();
        await using (var database = host.OpenDatabase())
        {
            var now = DateTime.UtcNow;
            database.ProcessingJobs.AddRange(new[] { ProcessingOperation.Thumbnail, ProcessingOperation.Tagging }
                .Select(operation => new ProcessingJob
                {
                    OwnerId = host.OwnerId, ItemId = garment.Id, Operation = operation, Status = ProcessingStatus.Running,
                    AttemptCount = 1, MaxAttempts = 2, LeaseToken = Guid.NewGuid(), LeaseUntilUtc = now.AddSeconds(-5),
                    NextAttemptUtc = now.AddMinutes(-1)
                }));
            await database.SaveChangesAsync(token);
        }
        await host.RestartAsync(token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        foreach (var operation in new[] { ProcessingOperation.Thumbnail, ProcessingOperation.Tagging })
        {
            var recovered = await owner.WaitForJobAsync(garment.Id, operation, token);
            Assert.Equal(ProcessingStatus.Succeeded, recovered.Status);
            Assert.Equal(2, recovered.AttemptCount);
        }
        var saved = await owner.GetAsync<ClothingDetail>($"clothes/{garment.Id}", token);
        Assert.Single(saved.Images, image => image.Kind == ImageKind.Thumbnail);
        Assert.Single(saved.Images, image => image.Kind == ImageKind.Original);
        Assert.Single(saved.Suggestions);
        Assert.Equal(garment.Name, saved.Name);
        Assert.Equal(ReviewState.Ready, saved.ReviewState);
    }

    [Fact]
    public async Task T07_T16_Filters_and_versions_apply_to_the_saved_wardrobe()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(9, new FixtureSettings(FakeAi: false), cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var garment = host.Garments[0];
        var changed = await owner.WriteAsync<ClothingDetail>(HttpMethod.Patch, $"clothes/{garment.Id}",
            new { expectedVersion = garment.Version, name = "Fixture changed" }, HttpStatusCode.OK, token);
        using var stale = await owner.SendAsync(HttpMethod.Patch, $"clothes/{garment.Id}",
            new { expectedVersion = garment.Version, name = "Stale fixture change" }, token);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("Fixture changed", (await owner.GetAsync<ClothingDetail>($"clothes/{garment.Id}", token)).Name);

        await owner.WriteAsync<ClothingDetail>(HttpMethod.Post, $"clothes/{garment.Id}/archive",
            new { expectedVersion = changed.Version }, HttpStatusCode.OK, token);
        Assert.Empty((await owner.GetAsync<PagedResponse<ClothingSummary>>("clothes?search=Fixture%20changed", token)).Items);
        Assert.Single((await owner.GetAsync<PagedResponse<ClothingSummary>>("clothes?includeArchived=true&search=Fixture%20changed", token)).Items);
        var unavailable = await owner.GetAsync<PagedResponse<ClothingSummary>>("clothes?availability=Unavailable", token);
        Assert.NotEmpty(unavailable.Items);
        Assert.All(unavailable.Items, item => Assert.Equal(Availability.Unavailable, item.Availability));
        using var draftUpload = await owner.UploadAsync(SyntheticWardrobe.Png(), "Fixture draft", Guid.NewGuid(), token);
        var draft = await FixtureSession.ReadAsync<ClothingDetail>(draftUpload, HttpStatusCode.Created, token);
        var drafts = await owner.GetAsync<PagedResponse<ClothingSummary>>("clothes?reviewState=Draft", token);
        Assert.Equal(draft.Id, Assert.Single(drafts.Items).Id);
        var first = await owner.GetAsync<PagedResponse<ClothingSummary>>("clothes?page=1&pageSize=3", token);
        var second = await owner.GetAsync<PagedResponse<ClothingSummary>>("clothes?page=2&pageSize=3", token);
        Assert.Collection(first.Items, item => Assert.NotNull(item), item => Assert.NotNull(item), item => Assert.NotNull(item));
        Assert.DoesNotContain(second.Items, item => first.Items.Any(previous => item.Id == previous.Id));
    }

    [Fact]
    public async Task T20_Real_recognition_without_consent_leaves_manual_mode_and_no_call_record()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(settings: new FixtureSettings(ConsentlessRealAi: true), cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var status = await owner.GetAsync<VisionProviderStatus>("recognition/status", token);
        Assert.False(status.IsAvailable);
        Assert.Equal("vision_consent_required", status.UnavailableCode);
        using var response = await owner.UploadAsync(SyntheticWardrobe.Png(), "Manual fixture", Guid.NewGuid(), token);
        var item = await FixtureSession.ReadAsync<ClothingDetail>(response, HttpStatusCode.Created, token);
        Assert.Equal("vision_consent_required", Assert.Single(item.Jobs, job => job.Operation == ProcessingOperation.Tagging).ErrorCode);
        await using var database = host.OpenDatabase();
        Assert.Empty(await database.ProviderCalls.ToListAsync(token));
    }
}

internal static class ProblemJson
{
    internal static async Task<JsonElement> ReadFromJsonElementAsync(this HttpContent content, CancellationToken token)
    {
        await using var stream = await content.ReadAsStreamAsync(token);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        return document.RootElement.Clone();
    }
}

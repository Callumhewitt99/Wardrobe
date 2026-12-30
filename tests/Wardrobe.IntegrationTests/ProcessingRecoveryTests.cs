using System.Net;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Fixtures;
using Xunit;

namespace Wardrobe.IntegrationTests;

public sealed class ProcessingRecoveryTests
{
    [Fact]
    public async Task T05_Worker_crash_preserves_the_lease_and_restart_finishes_the_same_job()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(1, cancellationToken: token);
        var path = $"clothes/{host.Garments[0].Id}";
        byte[] original;
        using (var before = new FixtureSession(host.CreateClient()))
        {
            await before.SignInAsync(host.Password, token);
            var item = await before.GetAsync<ClothingDetail>(path, token);
            original = await before.Client.GetByteArrayAsync(Assert.Single(item.Images, image => image.Kind == ImageKind.Original).Url, token);
        }

        await using var worker = await host.PauseTaggingAsync(host.Garments[0].Id, token);
        await using (var database = host.OpenDatabase())
        {
            var claimed = await database.ProcessingJobs.AsNoTracking().SingleAsync(token);
            Assert.Equal(worker.JobId, claimed.Id);
            Assert.Equal(ProcessingStatus.Running, claimed.Status);
            Assert.Equal(1, claimed.AttemptCount);
            Assert.NotNull(claimed.LeaseToken);
            Assert.True(claimed.LeaseUntilUtc > DateTime.UtcNow);

            await worker.CrashAsync();
            var interrupted = await database.ProcessingJobs.AsNoTracking().SingleAsync(token);
            Assert.Equal(ProcessingStatus.Running, interrupted.Status);
            Assert.Equal(claimed.LeaseToken, interrupted.LeaseToken);
            Assert.Equal(claimed.LeaseUntilUtc, interrupted.LeaseUntilUtc);
            Assert.Empty(await database.ClothingSuggestions.ToListAsync(token));

            // Advance this disposable lease instead of waiting for its full duration.
            var expired = DateTime.UtcNow.AddSeconds(-1);
            Assert.Equal(1, await database.ProcessingJobs.Where(row => row.Id == worker.JobId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.LeaseUntilUtc, (DateTime?)expired), token));
        }

        await host.RestartAsync(token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var recovered = await owner.WaitForJobAsync(host.Garments[0].Id, ProcessingOperation.Tagging, token);
        Assert.Equal(worker.JobId, recovered.Id);
        Assert.Equal(ProcessingStatus.Succeeded, recovered.Status);
        Assert.Equal(2, recovered.AttemptCount);
        var detail = await owner.GetAsync<ClothingDetail>(path, token);
        Assert.Single(detail.Suggestions);
        Assert.Single(detail.Images, image => image.Kind == ImageKind.Thumbnail);
        Assert.Equal(original, await owner.Client.GetByteArrayAsync(
            Assert.Single(detail.Images, image => image.Kind == ImageKind.Original).Url, token));
    }

    [Fact]
    public async Task T06_Owner_can_approve_a_garment_while_recognition_is_in_flight()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(1, cancellationToken: token);
        var id = host.Garments[0].Id;
        await using var worker = await host.PauseTaggingAsync(id, token);
        await host.RestartAsync(token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);

        var path = $"clothes/{id}";
        var before = await owner.GetAsync<ClothingDetail>(path, token);
        Assert.Equal(ProcessingStatus.Running, Assert.Single(before.Jobs).Status);
        var approved = await owner.WriteAsync<ClothingDetail>(HttpMethod.Post, path + "/approve",
            new { expectedVersion = before.Version, name = "Owner-approved fixture top", category = ClothingCategory.Top,
                notes = "Edited while recognition was waiting." }, HttpStatusCode.OK, token);

        await worker.ReleaseAsync(token);
        var after = await owner.GetAsync<ClothingDetail>(path, token);
        var suggestion = Assert.Single(after.Suggestions);
        Assert.Equal(ProcessingStatus.Succeeded, Assert.Single(after.Jobs).Status);
        Assert.Equal(ReviewState.Ready, after.ReviewState);
        Assert.Equal(approved.Name, after.Name);
        Assert.Equal(approved.Notes, after.Notes);
        Assert.Equal(approved.Version, after.Version);
        Assert.True(suggestion.IsStale);
        Assert.Equal(before.Version, suggestion.BaseItemVersion);
        Assert.Contains("name", suggestion.Fields.UncertainFields);

        using var conflict = await owner.SendAsync(HttpMethod.Post, $"{path}/suggestions/{suggestion.Id}/approve",
            new { expectedVersion = after.Version, name = "Stale suggested name" }, token);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("suggestion_stale", (await conflict.Content.ReadFromJsonElementAsync(token)).GetProperty("code").GetString());
        Assert.Equal(after.Name, (await owner.GetAsync<ClothingDetail>(path, token)).Name);
    }
}

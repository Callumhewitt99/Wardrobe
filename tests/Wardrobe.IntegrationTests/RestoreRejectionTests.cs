using System.Text.Json.Nodes;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Fixtures;
using Wardrobe.Infrastructure.Storage;
using Xunit;

namespace Wardrobe.IntegrationTests;

public sealed class RestoreRejectionTests
{
    [Theory]
    [InlineData("image", "A backup file checksum does not match.")]
    [InlineData("manifest", "The backup format or schema is incompatible with this release.")]
    public async Task T17_Restore_rejects_corruption_without_publishing_a_target(string fault, string expectedMessage)
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = await FixtureHost.StartAsync(1, cancellationToken: token);
        using var owner = new FixtureSession(host.CreateClient());
        await owner.SignInAsync(host.Password, token);
        var garment = await owner.GetAsync<ClothingDetail>($"clothes/{host.Garments[0].Id}", token);
        var image = Assert.Single(garment.Images, row => row.Kind == ImageKind.Original);
        var original = await owner.Client.GetByteArrayAsync(image.Url, token);
        await host.StopAsync();

        var parent = Directory.GetParent(host.DataRoot)!.FullName;
        var source = Path.Combine(parent, "fixture-backup");
        var target = Path.Combine(parent, "fixture-restore");
        await using (var database = host.OpenDatabase())
        {
            var backup = new DataBackup(new PrivateDataDirectory(host.DataRoot), database, TimeProvider.System);
            await backup.CreateAsync(source, token);
            Directory.CreateDirectory(target);
            var marker = Path.Combine(target, "fixture-existing.txt");
            await File.WriteAllTextAsync(marker, "Keep existing data", token);
            await Assert.ThrowsAsync<InvalidOperationException>(() => backup.RestoreAsync(source, target, token));
            Assert.Equal("Keep existing data", await File.ReadAllTextAsync(marker, token));
            Assert.Single(Directory.EnumerateFileSystemEntries(target));

            var newTarget = Path.Combine(parent, "fixture-restore-corrupt");
            if (fault == "image")
            {
                var objectPath = Directory.EnumerateFiles(Path.Combine(source, "objects")).First();
                var bytes = await File.ReadAllBytesAsync(objectPath, token);
                bytes[^1] ^= 1;
                await File.WriteAllBytesAsync(objectPath, bytes, token);
            }
            else
            {
                var manifest = Path.Combine(source, ".threadkeep-backup.json");
                var contents = JsonNode.Parse(await File.ReadAllTextAsync(manifest, token))!.AsObject();
                contents["formatVersion"] = 0;
                await File.WriteAllTextAsync(manifest, contents.ToJsonString(), token);
            }

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => backup.RestoreAsync(source, newTarget, token));
            Assert.Equal(expectedMessage, error.Message);
            Assert.False(Directory.Exists(newTarget));
            Assert.Empty(Directory.EnumerateDirectories(parent, ".threadkeep-transfer-*"));
        }

        await host.RestartAsync(token);
        using var recovered = new FixtureSession(host.CreateClient());
        await recovered.SignInAsync(host.Password, token);
        Assert.Equal(original, await recovered.Client.GetByteArrayAsync(image.Url, token));
    }
}

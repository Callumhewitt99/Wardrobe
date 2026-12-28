using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Wardrobe.Infrastructure.Persistence;

namespace Wardrobe.Infrastructure.Storage;

[method: JsonConstructor]
internal sealed record BackupFile(string Path, long Bytes, string Sha256);
[method: JsonConstructor]
internal sealed record BackupManifest(int FormatVersion, string SchemaSha256, DateTime CreatedUtc, IReadOnlyList<BackupFile> Files);

public sealed class DataBackup(PrivateDataDirectory storage, WardrobeDbContext model, TimeProvider timeProvider)
{
    private const int FormatVersion = 1;
    private const string ManifestName = ".threadkeep-backup.json";
    private const string DatabaseName = "wardrobe.db";
    private const int MaxManifestBytes = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false, MaxDepth = 8
    };

    public async Task CreateAsync(string destination, CancellationToken cancellationToken)
    {
        var target = NewTarget(destination, storage.Root);
        storage.RequireDatabase();
        storage.Prepare();
        await using var operationLock = storage.AcquireOperationLock();
        var schema = BackupDatabase.ExpectedSchema(model);
        await StageAsync(target, async stage =>
        {
            var rooted = new PrivateDataDirectory(stage);
            Directory.CreateDirectory(Path.Combine(stage, "objects"));
            var snapshot = Path.Combine(stage, DatabaseName);
            BackupDatabase.MakeSnapshot(storage.DatabasePath, snapshot);
            rooted.RestrictFile(snapshot);
            var assets = BackupDatabase.Inspect(snapshot, schema, redactCredentials: true);
            var manifestFiles = new List<BackupFile> { await DescribeAsync(snapshot, DatabaseName, cancellationToken) };
            foreach (var entry in assets.Values.OrderBy(entry => entry.Path, StringComparer.Ordinal))
            {
                await CopyVerifiedAsync(storage.ResolveObjectPath(entry.Path), rooted.ResolveObjectPath(entry.Path),
                    entry, rooted, cancellationToken);
                manifestFiles.Add(entry);
            }
            var manifest = new BackupManifest(FormatVersion, schema, timeProvider.GetUtcNow().UtcDateTime, manifestFiles);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(manifest, Json);
            if (bytes.Length > MaxManifestBytes) throw new InvalidOperationException("The backup manifest exceeds its size limit.");
            var manifestPath = Path.Combine(stage, ManifestName);
            await File.WriteAllBytesAsync(manifestPath, bytes, cancellationToken);
            rooted.RestrictFile(manifestPath);
        }, cancellationToken);
    }

    public async Task RestoreAsync(string sourceDirectory, string destination, CancellationToken cancellationToken)
    {
        var source = new PrivateDataDirectory(sourceDirectory);
        PrivateDataDirectory.RejectLinks(source.Root);
        var target = NewTarget(destination, source.Root, storage.Root);
        var schema = BackupDatabase.ExpectedSchema(model);
        var entries = await ReadManifestAsync(source, schema, cancellationToken);
        await StageAsync(target, async stage =>
        {
            var restored = new PrivateDataDirectory(stage);
            restored.Prepare();
            await CopyVerifiedAsync(source.DatabasePath, restored.DatabasePath, entries[DatabaseName], restored, cancellationToken);
            var assets = BackupDatabase.Inspect(restored.DatabasePath, schema, redactCredentials: false);
            if (assets.Count != entries.Count - 1 ||
                assets.Any(pair => !entries.TryGetValue(pair.Key, out var file) || file != pair.Value))
                throw new InvalidOperationException("The image manifest does not match the saved database.");

            foreach (var entry in assets.Values.OrderBy(entry => entry.Path, StringComparer.Ordinal))
                await CopyVerifiedAsync(source.ResolveObjectPath(entry.Path), restored.ResolveObjectPath(entry.Path),
                    entry, restored, cancellationToken);
        }, cancellationToken);
    }

    private static async Task<Dictionary<string, BackupFile>> ReadManifestAsync(PrivateDataDirectory source,
        string schema, CancellationToken cancellationToken)
    {
        var manifestPath = Path.Combine(source.Root, ManifestName);
        PrivateDataDirectory.RejectLinks(manifestPath);
        await using var stream = File.OpenRead(manifestPath);
        if (stream.Length is < 1 or > MaxManifestBytes) throw new InvalidOperationException("Invalid backup manifest size.");
        var bytes = new byte[(int)stream.Length];
        await stream.ReadExactlyAsync(bytes, cancellationToken);
        if (stream.ReadByte() != -1) throw new InvalidOperationException("The manifest changed while reading.");
        var manifest = JsonSerializer.Deserialize<BackupManifest>(bytes, Json);
        if (manifest is not { FormatVersion: FormatVersion } || manifest.SchemaSha256 != schema ||
            manifest.CreatedUtc.Kind != DateTimeKind.Utc || manifest.Files is null)
            throw new InvalidOperationException("The backup format or schema is incompatible with this release.");

        var entries = new Dictionary<string, BackupFile>(StringComparer.Ordinal);
        foreach (var entry in manifest.Files)
        {
            if (entry is null || entry.Path is null || entry.Bytes < 1 || entry.Sha256 is not { Length: 64 } ||
                entry.Sha256.Any(character => character is not (>= '0' and <= '9' or >= 'a' and <= 'f')) ||
                !entries.TryAdd(entry.Path, entry))
                throw new InvalidOperationException("Invalid or duplicate file information in the backup manifest.");
            if (entry.Path != DatabaseName) source.ResolveObjectPath(entry.Path);
        }
        if (!entries.ContainsKey(DatabaseName)) throw new InvalidOperationException("The backup is missing the database.");

        var top = Directory.EnumerateFileSystemEntries(source.Root).Select(Path.GetFileName).ToHashSet(StringComparer.Ordinal);
        if (!top.SetEquals([DatabaseName, ManifestName, "objects"]))
            throw new InvalidOperationException("The backup directory contains missing or unexpected files.");
        var objectFolder = Path.Combine(source.Root, "objects");
        PrivateDataDirectory.RejectLinks(objectFolder);
        var objectKeys = Directory.EnumerateFileSystemEntries(objectFolder)
            .Select(path => "objects/" + Path.GetFileName(path)).ToHashSet(StringComparer.Ordinal);
        if (!objectKeys.SetEquals(entries.Keys.Where(key => key != DatabaseName)))
            throw new InvalidOperationException("The backup objects and manifest do not match.");
        return entries;
    }

    private static async Task CopyVerifiedAsync(string source, string destination, BackupFile entry,
        PrivateDataDirectory storage, CancellationToken cancellationToken)
    {
        PrivateDataDirectory.RejectLinks(source);
        storage.ValidateManagedPath(destination);
        await using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true))
        {
            if (input.Length != entry.Bytes) throw new InvalidOperationException("A backup file size does not match.");
            await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[65536];
            long total = 0;
            while (true)
            {
                var count = await input.ReadAsync(buffer, cancellationToken);
                if (count == 0) break;
                total += count;
                if (total > entry.Bytes) throw new InvalidOperationException("A backup file changed while reading.");
                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            }
            if (total != entry.Bytes || Convert.ToHexStringLower(hash.GetHashAndReset()) != entry.Sha256)
                throw new InvalidOperationException("A backup file checksum does not match.");
            await output.FlushAsync(cancellationToken);
            output.Flush(flushToDisk: true);
        }
        storage.RestrictFile(destination);
    }

    private static async Task<BackupFile> DescribeAsync(string path, string name, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return new BackupFile(name, stream.Length, Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken)));
    }

    private static string NewTarget(string destination, params string[] protectedRoots)
    {
        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        PrivateDataDirectory.RejectLinks(target);
        if (File.Exists(target) || Directory.Exists(target) || Directory.GetParent(target) is not { Exists: true } ||
            protectedRoots.Any(root => Overlaps(target, root)))
            throw new InvalidOperationException("Choose a new, separate directory under an existing private parent.");
        return target;
    }

    public static bool Overlaps(string first, string second) => Contains(first, second) || Contains(second, first);

    private static bool Contains(string parent, string child)
    {
        var relative = Path.GetRelativePath(parent, child);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static async Task StageAsync(string target, Func<string, Task> operation, CancellationToken cancellationToken)
    {
        var parent = Directory.GetParent(target)!.FullName;
        var stage = Path.Combine(parent, ".threadkeep-transfer-" + Guid.NewGuid().ToString("N"));
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(stage);
        else Directory.CreateDirectory(stage, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            PrivateDataDirectory.RestrictDirectory(stage);
            await operation(stage);
            cancellationToken.ThrowIfCancellationRequested();
            PrivateDataDirectory.RejectLinks(target);
            if (Directory.Exists(target) || File.Exists(target))
                throw new InvalidOperationException("The destination appeared during the operation.");
            Directory.Move(stage, target);
        }
        catch
        {
            // Only clean the generated staging directory, never the user's destination or source.
            try { PrivateDataDirectory.RejectLinks(stage); Directory.Delete(stage, recursive: true); }
            catch { }
            throw;
        }
    }
}

using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Images;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Infrastructure.Images;

public sealed class PrivateAssetStore(PrivateDataDirectory directory, WardrobeMediaOptions options)
{
    public string NewStage() => directory.NewStagingPath();

    public FileStream CreateStage(string path)
    {
        directory.ValidateManagedPath(path);
        var settings = new FileStreamOptions
        {
            Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
            BufferSize = 65536, Options = FileOptions.Asynchronous
        };
        if (!OperatingSystem.IsWindows()) settings.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(path, settings);
    }

    public async Task<(string Path, string Hash)> StageUploadAsync(Stream source, CancellationToken cancellationToken)
    {
        var path = NewStage();
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var destination = CreateStage(path))
            {
                var buffer = new byte[65536];
                long length = 0;
                while (true)
                {
                    var read = await source.ReadAsync(buffer, cancellationToken);
                    if (read == 0) break;
                    length += read;
                    if (length > options.MaxUploadBytes)
                        throw new WardrobeRequestException(413, "upload_too_large", "The image exceeds the upload size limit.");
                    hash.AppendData(buffer, 0, read);
                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                if (length == 0) throw new WardrobeRequestException(400, "image_empty", "Choose a nonempty image.");
                await destination.FlushAsync(cancellationToken);
            }
            return (path, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        }
        catch { DeleteStage(path); throw; }
    }

    public async Task<PreparedImage> PublishPngAsync(string stagePath, int width, int height, CancellationToken cancellationToken)
    {
        var key = "objects/" + Guid.NewGuid().ToString("N") + ".png";
        var finalPath = directory.ResolveObjectPath(key);
        long size;
        string checksum;
        await using (var source = OpenStage(stagePath))
        {
            size = source.Length;
            checksum = Convert.ToHexString(await SHA256.HashDataAsync(source, cancellationToken)).ToLowerInvariant();
        }
        cancellationToken.ThrowIfCancellationRequested();
        File.Move(stagePath, finalPath);
        return new PreparedImage(key, width, height, size, checksum);
    }

    public FileStream OpenStage(string path)
    {
        directory.ValidateManagedPath(path);
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous);
    }

    public FileStream OpenObject(string key)
    {
        var path = directory.ResolveObjectPath(key);
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous);
    }

    public void DeleteStage(string path)
    {
        directory.ValidateManagedPath(path);
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public async Task DeleteIfUnreferencedAsync(string key, DbContextOptions<WardrobeDbContext> databaseOptions,
        TimeProvider timeProvider)
    {
        try
        {
            await using var database = new WardrobeDbContext(databaseOptions, new FixedOwner(null), timeProvider);
            if (await database.ClothingImages.IgnoreQueryFilters().AnyAsync(row => row.StorageKey == key))
                return;
            File.Delete(directory.ResolveObjectPath(key));
        }
        catch (Exception)
        {
            // A commit can succeed even if its acknowledgement fails. Keep the object if reference checks fail.
            // The durable cleanup pass will reconsider it after its grace period.
        }
    }

    public IEnumerable<string> StaleStagePaths(DateTime cutoffUtc) =>
        Directory.EnumerateFiles(Path.Combine(directory.Root, "staging"), "*.tmp")
            .Where(path => Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _))
            .Where(path => File.GetLastWriteTimeUtc(path) < cutoffUtc);

    public IEnumerable<string> StaleObjectKeys(DateTime cutoffUtc) =>
        Directory.EnumerateFiles(Path.Combine(directory.Root, "objects"), "*.png")
            .Where(path => File.GetLastWriteTimeUtc(path) < cutoffUtc)
            .Select(path => "objects/" + Path.GetFileName(path));
}

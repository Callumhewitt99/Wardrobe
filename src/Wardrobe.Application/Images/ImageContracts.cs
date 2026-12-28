namespace Wardrobe.Application.Images;

public sealed record WardrobeMediaOptions(
    long MaxUploadBytes, long MaxImagePixels, int MaxJobAttempts,
    int ThumbnailLongEdge = 480, int JobTimeoutSeconds = 60, int JobLeaseSeconds = 300,
    int UploadLeaseMinutes = 10, int IdempotencyHours = 24, int StagingGraceHours = 1,
    int OrphanGraceHours = 24);

public sealed record PreparedImage(string StorageKey, int Width, int Height, long ByteCount, string Sha256);
public sealed record LocalBackgroundRemovalOptions(string? PythonPath, string? ModelPath)
{
    public const string ConfigurationRequiredCode = "background_removal_configuration_required";
}
public sealed record BackgroundRemovalStatus(bool IsAvailable, string? UnavailableCode, string Detail);

public interface IImageProcessor
{
    Task<PreparedImage> SanitiseOriginalAsync(string rawStagingPath, CancellationToken cancellationToken);
    Task<PreparedImage> CreateThumbnailAsync(string originalStorageKey, CancellationToken cancellationToken);
    Task<PreparedImage> CreateRecognitionImageAsync(string originalStorageKey, CancellationToken cancellationToken);
    Task<PreparedImage> CreateBackgroundRemovedImageAsync(string originalStorageKey, CancellationToken cancellationToken);
}

public interface IBackgroundRemovalProcessor
{
    BackgroundRemovalStatus Status { get; }
    Task<PreparedImage> ProcessAsync(string originalStorageKey, CancellationToken cancellationToken);
}

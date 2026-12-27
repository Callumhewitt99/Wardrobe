namespace Wardrobe.Application.Contracts;

public sealed class ConcurrencyConflictException(long? currentVersion = null) : Exception("The resource version changed.")
{
    public long? CurrentVersion { get; } = currentVersion;

    public static void RequireVersion(long currentVersion, long expectedVersion)
    {
        if (expectedVersion < 1 || expectedVersion != currentVersion)
            throw new ConcurrencyConflictException(currentVersion);
    }
}

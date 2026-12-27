using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Security;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Infrastructure.Security;

/// <summary>Host-only operations. Do not expose this service through an HTTP endpoint.</summary>
public sealed class OwnerAdministration(
    WardrobeDbContext database,
    PrivateDataDirectory storage,
    IPasswordHasher<Owner> hasher)
{
    public async Task SetupAsync(string displayName, string password, CancellationToken cancellationToken)
    {
        ValidatePassword(password);
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 100 || displayName.Any(char.IsControl))
            throw new ArgumentException("The display name must contain 1–100 printable characters.");
        storage.Prepare();
        await using var setupLock = AcquireSetupLock();
        // Explicit fresh-schema initialization only; no migrations, upgrades, drops, or startup schema changes.
        database.Database.SetConnectionString(storage.ConnectionString(create: true));
        await database.Database.EnsureCreatedAsync(cancellationToken);
        storage.RestrictFile(storage.DatabasePath);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await database.Owners.IgnoreQueryFilters().AnyAsync(cancellationToken))
            throw new OwnerAlreadyConfiguredException();

        var owner = new Owner { DisplayName = displayName.Trim(), PasswordHash = "" };
        owner.PasswordHash = hasher.HashPassword(owner, password);
        using var identityWrite = database.AllowIdentityWrites();
        database.Owners.Add(owner);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ResetPasswordAsync(string password, CancellationToken cancellationToken)
    {
        ValidatePassword(password);
        storage.Prepare();
        storage.RequireDatabase();
        await using var setupLock = AcquireSetupLock();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var owner = await database.Owners.IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken)
            ?? throw new OwnerSetupRequiredException();
        using var identityWrite = database.AllowIdentityWrites();
        owner.PasswordHash = hasher.HashPassword(owner, password);
        owner.SecurityStamp = Guid.NewGuid();
        await database.SaveChangesAsync(cancellationToken);
        await database.OwnerSessions.IgnoreQueryFilters().Where(row => row.OwnerId == owner.Id)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private FileStream AcquireSetupLock()
    {
        var lockPath = Path.Combine(storage.Root, ".owner-setup.lock");
        var handle = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
            storage.RestrictFile(lockPath);
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(password) || password.Any(char.IsControl))
            throw new ArgumentException("Use a password of 12–128 characters without control characters.");
    }
}

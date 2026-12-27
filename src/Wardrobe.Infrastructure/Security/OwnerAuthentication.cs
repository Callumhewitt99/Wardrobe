using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Security;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Infrastructure.Security;

public sealed class OwnerAuthentication(
    WardrobeDbContext database,
    PrivateDataDirectory storage,
    OwnerPasswordVerifier verifier,
    IPasswordHasher<Owner> hasher,
    OwnerAuthenticationOptions options,
    TimeProvider timeProvider) : IOwnerAuthentication
{
    public async Task<AuthenticatedOwner?> SignInAsync(string password, CancellationToken cancellationToken)
    {
        storage.RequireDatabase();
        // This is the sole anonymous owner lookup, limited to password verification.
        var owner = await database.Owners.IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken);
        var result = verifier.Verify(owner, password);
        if (owner is null || result == PasswordVerificationResult.Failed) return null;

        var expiresUtc = timeProvider.GetUtcNow().UtcDateTime.AddMinutes(options.IdleMinutes);
        var session = new OwnerSession { OwnerId = owner.Id, SecurityStamp = owner.SecurityStamp, ExpiresUtc = expiresUtc };
        using var identityWrite = database.AllowIdentityWrites();
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            owner.PasswordHash = hasher.HashPassword(owner, password);
        database.OwnerSessions.Add(session);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            var cleanupBefore = timeProvider.GetUtcNow().UtcDateTime;
            await database.OwnerSessions.IgnoreQueryFilters()
                .Where(row => row.ExpiresUtc <= cleanupBefore).ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return null;
        }
        return new AuthenticatedOwner(Summary(owner), session.Id, expiresUtc);
    }

    public async Task<ValidatedSession?> ValidateSessionAsync(Guid ownerId, Guid sessionId, CancellationToken cancellationToken)
    {
        if (!File.Exists(storage.DatabasePath)) return null;
        storage.RequireDatabase();
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var session = await (
            from ticket in database.OwnerSessions.IgnoreQueryFilters().AsNoTracking()
            join owner in database.Owners.IgnoreQueryFilters().AsNoTracking() on ticket.OwnerId equals owner.Id
            where ticket.Id == sessionId && owner.Id == ownerId && ticket.SecurityStamp == owner.SecurityStamp &&
                  ticket.ExpiresUtc > now
            select new { ticket.ExpiresUtc, Owner = new OwnerSummary(owner.Id, owner.DisplayName, owner.TimeZoneId, owner.CurrencyCode) })
            .SingleOrDefaultAsync(cancellationToken);
        if (session is null) return null;

        var renew = session.ExpiresUtc - now < TimeSpan.FromMinutes(options.IdleMinutes / 2.0);
        var expiresUtc = renew ? now.AddMinutes(options.IdleMinutes) : session.ExpiresUtc;
        if (renew)
        {
            var changed = await database.OwnerSessions.IgnoreQueryFilters()
                .Where(row => row.Id == sessionId && row.OwnerId == ownerId && row.ExpiresUtc > now &&
                    database.Owners.IgnoreQueryFilters().Any(owner => owner.Id == ownerId && owner.SecurityStamp == row.SecurityStamp))
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ExpiresUtc, expiresUtc), cancellationToken);
            if (changed != 1) return null;
        }
        return new ValidatedSession(session.Owner, expiresUtc, renew);
    }

    public Task SignOutAsync(Guid ownerId, Guid sessionId, CancellationToken cancellationToken) =>
        database.OwnerSessions.IgnoreQueryFilters().Where(row => row.OwnerId == ownerId && row.Id == sessionId)
            .ExecuteDeleteAsync(cancellationToken);

    private static OwnerSummary Summary(Owner owner) =>
        new(owner.Id, owner.DisplayName, owner.TimeZoneId, owner.CurrencyCode);
}

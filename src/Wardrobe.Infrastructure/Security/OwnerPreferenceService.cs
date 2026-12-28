using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Security;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;

namespace Wardrobe.Infrastructure.Security;

public sealed class OwnerPreferenceService(WardrobeDbContext database) : IOwnerPreferences
{
    public async Task<OwnerPreferences> ReadAsync(CancellationToken cancellationToken)
    {
        var owner = await database.Owners.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw new OwnerSetupRequiredException();
        return Summary(owner);
    }

    public async Task<OwnerPreferences> UpdateAsync(UpdateOwnerPreferences request, CancellationToken cancellationToken)
    {
        var name = request.DisplayName?.Trim();
        var zone = request.TimeZoneId?.Trim();
        var currency = request.CurrencyCode?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(name) || name.Length > 100 || name.Any(char.IsControl) ||
            string.IsNullOrEmpty(zone) || zone.Length > 100 || zone.Any(char.IsControl) ||
            currency is not { Length: 3 } || currency.Any(character => character is < 'A' or > 'Z') ||
            request.ExpectedVersion < 1 || !Enum.IsDefined(request.DefaultDressPreference))
            throw new WardrobeRequestException(400, "invalid_owner_preferences", "Check the display name, time zone, currency and dress preference.");
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(zone); }
        catch (Exception error) when (error is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new WardrobeRequestException(400, "invalid_time_zone", "Use a time zone ID supported by the host.");
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var owner = await database.Owners.SingleOrDefaultAsync(cancellationToken) ?? throw new OwnerSetupRequiredException();
        ConcurrencyConflictException.RequireVersion(owner.Version, request.ExpectedVersion);
        owner.DisplayName = name;
        owner.TimeZoneId = zone;
        owner.CurrencyCode = currency;
        owner.DefaultDressPreference = request.DefaultDressPreference;
        owner.AllowClothingReuse = request.AllowClothingReuse;
        using (database.AllowIdentityWrites())
            await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Summary(owner);
    }

    private static OwnerPreferences Summary(Owner owner) => new(
        new OwnerSummary(owner.Id, owner.DisplayName, owner.TimeZoneId, owner.CurrencyCode),
        owner.DefaultDressPreference, owner.AllowClothingReuse, owner.Version);
}

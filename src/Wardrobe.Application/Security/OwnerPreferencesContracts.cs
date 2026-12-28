using System.Text.Json.Serialization;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Security;

public sealed record OwnerPreferences(OwnerSummary Owner, Formality DefaultDressPreference, bool AllowClothingReuse, long Version);

public sealed record UpdateOwnerPreferences(
    [property: JsonRequired] long ExpectedVersion,
    [property: JsonRequired] string DisplayName,
    [property: JsonRequired] string TimeZoneId,
    [property: JsonRequired] string CurrencyCode,
    [property: JsonRequired] Formality DefaultDressPreference,
    [property: JsonRequired] bool AllowClothingReuse);

public interface IOwnerPreferences
{
    Task<OwnerPreferences> ReadAsync(CancellationToken cancellationToken);
    Task<OwnerPreferences> UpdateAsync(UpdateOwnerPreferences request, CancellationToken cancellationToken);
}

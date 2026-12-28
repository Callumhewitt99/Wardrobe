using System.Text.Json.Serialization;
using Wardrobe.Application.Contracts;

namespace Wardrobe.Application.Wardrobe;

public sealed record FavouriteUpdate([property: JsonRequired] long ExpectedVersion, [property: JsonRequired] bool IsFavourite);
public sealed record LaundrySelection([property: JsonRequired] Guid Id, [property: JsonRequired] long ExpectedVersion);
public sealed record LaundryUpdate([property: JsonRequired] bool InLaundry, [property: JsonRequired] IReadOnlyList<LaundrySelection> Items);

public sealed record GarmentUsage(Guid Id, string Name, bool IsArchived, long WearCount,
    string? PurchasePriceMinor, string? CurrencyCode, string? CostPerWearMinor);

public interface IWardrobeStatistics
{
    Task<PagedResponse<GarmentUsage>> ListAsync(int page, int pageSize, bool includeArchived, CancellationToken cancellationToken);
}

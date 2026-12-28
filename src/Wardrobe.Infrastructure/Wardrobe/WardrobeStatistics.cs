using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Security;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Infrastructure.Persistence;

namespace Wardrobe.Infrastructure.Wardrobe;

public sealed class WardrobeStatistics(WardrobeDbContext database, ICurrentOwner currentOwner) : IWardrobeStatistics
{
    public async Task<PagedResponse<GarmentUsage>> ListAsync(int page, int pageSize, bool includeArchived,
        CancellationToken cancellationToken)
    {
        if (currentOwner.OwnerId is null)
            throw new WardrobeRequestException(401, "authentication_required", "Sign in to continue.");
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100)
            throw new WardrobeRequestException(400, "invalid_pagination", "Use a supported statistics page and page size.");

        var query = database.ClothingItems.AsNoTracking();
        if (!includeArchived) query = query.Where(item => item.ArchivedUtc == null);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(item => new
            {
                item.Id, item.Name, item.ArchivedUtc, item.CurrencyCode, item.PurchasePriceMinor,
                WearCount = database.WearEventItems.LongCount(wear => wear.ClothingItemId == item.Id)
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<GarmentUsage>(items.Select(item => new GarmentUsage(item.Id, item.Name,
            item.ArchivedUtc.HasValue, item.WearCount, item.PurchasePriceMinor?.ToString(CultureInfo.InvariantCulture),
            item.CurrencyCode, CostPerWear(item.PurchasePriceMinor, item.WearCount))).ToArray(), page, pageSize, total);
    }

    private static string? CostPerWear(long? priceMinor, long wears)
    {
        if (priceMinor is not long price || wears == 0) return null;
        var (whole, remainder) = Math.DivRem(price, wears);
        // Round half up in integer minor units without overflowing a large price or count.
        if (remainder >= wears - remainder) whole++;
        return whole.ToString(CultureInfo.InvariantCulture);
    }
}

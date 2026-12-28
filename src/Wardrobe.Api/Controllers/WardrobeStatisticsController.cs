using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/wardrobe/statistics")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WardrobeStatisticsController(IWardrobeStatistics statistics) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<GarmentUsage>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<GarmentUsage>> List(CancellationToken cancellationToken,
        int page = 1, int pageSize = 24, bool includeArchived = false) =>
        statistics.ListAsync(page, pageSize, includeArchived, cancellationToken);
}

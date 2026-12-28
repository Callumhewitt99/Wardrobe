using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Styling;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/wear-events")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WearEventsController(IWearHistory history) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<WearSummary>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<WearSummary>> List(CancellationToken cancellationToken, Guid? outfitId = null,
        Guid? clothingItemId = null, DateOnly? from = null, DateOnly? through = null, int page = 1, int pageSize = 24) =>
        history.ListAsync(outfitId, clothingItemId, from, through, page, pageSize, cancellationToken);

    [HttpPost]
    [RequestSizeLimit(16384)]
    [ProducesResponseType<WearSummary>(StatusCodes.Status201Created)]
    public async Task<ActionResult<WearSummary>> Record(RecordWearRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await history.RecordAsync(request, cancellationToken));
}

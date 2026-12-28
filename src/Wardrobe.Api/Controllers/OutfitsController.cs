using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Styling;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/outfits")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OutfitsController(IOutfitCatalog outfits) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<OutfitDetail>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<OutfitDetail>> List(CancellationToken cancellationToken, int page = 1, int pageSize = 24) =>
        outfits.ListAsync(page, pageSize, cancellationToken);

    [HttpGet("{id:guid}", Name = "GetOutfit")]
    [ProducesResponseType<OutfitDetail>(StatusCodes.Status200OK)]
    public Task<OutfitDetail> Get(Guid id, CancellationToken cancellationToken) => outfits.GetAsync(id, cancellationToken);

    [HttpPost]
    [RequestSizeLimit(32768)]
    [ProducesResponseType<OutfitDetail>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OutfitDetail>> Save(SaveOutfitRequest request, CancellationToken cancellationToken)
    {
        var result = await outfits.SaveAsync(request, cancellationToken);
        return CreatedAtRoute("GetOutfit", new { id = result.Id }, result);
    }

    [HttpPatch("{id:guid}")]
    [RequestSizeLimit(32768)]
    [ProducesResponseType<OutfitDetail>(StatusCodes.Status200OK)]
    public Task<OutfitDetail> Edit(Guid id, EditOutfitRequest request, CancellationToken cancellationToken) =>
        outfits.EditAsync(id, request.ToEdit(), cancellationToken);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromQuery, Range(1, long.MaxValue)] long expectedVersion,
        CancellationToken cancellationToken)
    {
        await outfits.DeleteAsync(id, expectedVersion, cancellationToken);
        return NoContent();
    }
}

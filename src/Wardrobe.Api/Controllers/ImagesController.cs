using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/images")]
public sealed class ImagesController(IClothingCatalog catalog) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [Produces("image/png")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var image = await catalog.OpenImageAsync(id, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(image.Content, image.MimeType, enableRangeProcessing: false);
    }
}

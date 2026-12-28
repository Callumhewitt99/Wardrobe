using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wardrobe.Application.Styling;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/stylist")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StylistController(IStylist stylist) : ControllerBase
{
    [HttpPost("generate")]
    [RequestSizeLimit(16384)]
    [EnableRateLimiting("owner-stylist")]
    [ProducesResponseType<OutfitGeneration>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<OutfitGeneration> Generate(GenerateOutfitsRequest request, CancellationToken cancellationToken) =>
        stylist.GenerateAsync(request, cancellationToken);
}

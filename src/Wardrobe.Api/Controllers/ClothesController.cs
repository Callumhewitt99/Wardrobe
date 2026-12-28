using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wardrobe.Api.Contracts;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Images;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/clothes")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ClothesController(IClothingCatalog catalog, IClothingUpload uploads, WardrobeMediaOptions options,
    IBackgroundRemovalProcessor backgroundRemoval) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<ClothingSummary>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<ClothingSummary>> List([FromQuery] ClothingQueryRequest request, CancellationToken cancellationToken) =>
        catalog.ListAsync(request.ToQuery(), cancellationToken);

    [HttpGet("background-removal/status")]
    [ProducesResponseType<BackgroundRemovalStatus>(StatusCodes.Status200OK)]
    public BackgroundRemovalStatus GetBackgroundRemovalStatus() => backgroundRemoval.Status;

    [HttpGet("{id:guid}", Name = "GetClothingItem")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ClothingDetail> Get(Guid id, CancellationToken cancellationToken) => catalog.GetAsync(id, cancellationToken);

    [HttpPost]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("owner-upload")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ClothingDetail>> Upload([FromForm] UploadClothingRequest request, CancellationToken cancellationToken)
    {
        if (!Request.Headers.TryGetValue("Idempotency-Key", out var keys) || keys.Count != 1 ||
            !Guid.TryParseExact(keys[0], "D", out var key) || key == Guid.Empty)
            throw new WardrobeRequestException(400, "idempotency_key_required", "Supply a nonempty UUID Idempotency-Key header.");
        if (Request.Form.Files.Count != 1 || !Request.Form.Files[0].Name.Equals("image", StringComparison.OrdinalIgnoreCase) ||
            Request.Form.Keys.Any(name => !name.Equals("name", StringComparison.OrdinalIgnoreCase) &&
                !name.Equals("__RequestVerificationToken", StringComparison.Ordinal)))
            throw new WardrobeRequestException(400, "invalid_upload_fields", "Upload one image and an optional name only.");
        var image = request.Image!;
        if (image.Length > options.MaxUploadBytes)
            throw new WardrobeRequestException(413, "upload_too_large", "The image exceeds the upload size limit.");
        await using var content = image.OpenReadStream();
        var result = await uploads.UploadAsync(new UploadContent(content, key, request.Name), cancellationToken);
        return CreatedAtRoute("GetClothingItem", new { id = result.Id }, result);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    public Task<ClothingDetail> Edit(Guid id, EditClothingRequest request, CancellationToken cancellationToken) =>
        catalog.EditAsync(id, request.ToPatch(), false, cancellationToken);

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    public Task<ClothingDetail> Approve(Guid id, EditClothingRequest request, CancellationToken cancellationToken) =>
        catalog.EditAsync(id, request.ToPatch(), true, cancellationToken);

    [HttpPatch("{id:guid}/favourite")]
    [RequestSizeLimit(2048)]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    public Task<ClothingDetail> SetFavourite(Guid id, FavouriteUpdate request, CancellationToken cancellationToken) =>
        catalog.SetFavouriteAsync(id, request, cancellationToken);

    [HttpPatch("laundry")]
    [RequestSizeLimit(8192)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetLaundry(LaundryUpdate request, CancellationToken cancellationToken)
    {
        await catalog.SetLaundryAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    public Task<ClothingDetail> Archive(Guid id, ExpectedVersionRequest request, CancellationToken cancellationToken) =>
        catalog.SetArchivedAsync(id, request.ExpectedVersion, true, cancellationToken);

    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    public Task<ClothingDetail> Restore(Guid id, ExpectedVersionRequest request, CancellationToken cancellationToken) =>
        catalog.SetArchivedAsync(id, request.ExpectedVersion, false, cancellationToken);

    [HttpGet("{id:guid}/jobs")]
    [ProducesResponseType<IReadOnlyList<JobSummary>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<JobSummary>> Jobs(Guid id, CancellationToken cancellationToken) =>
        catalog.JobsAsync(id, cancellationToken);

    [HttpPost("{id:guid}/jobs/retry")]
    [ProducesResponseType<JobSummary>(StatusCodes.Status202Accepted)]
    public async Task<ActionResult<JobSummary>> Retry(Guid id, RetryClothingJobRequest request, CancellationToken cancellationToken) =>
        Accepted(await catalog.RetryAsync(id, request.Operation!.Value, cancellationToken));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wardrobe.Api.Contracts;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384)]
public sealed class RecognitionController(IClothingRecognition recognition) : ControllerBase
{
    [HttpGet("api/v1/recognition/status")]
    [ProducesResponseType<VisionProviderStatus>(StatusCodes.Status200OK)]
    public VisionProviderStatus Status() => recognition.Status;

    [HttpGet("api/v1/clothes/{id:guid}/suggestions")]
    [ProducesResponseType<IReadOnlyList<ClothingSuggestionSummary>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<ClothingSuggestionSummary>> List(Guid id, CancellationToken cancellationToken) =>
        recognition.ListAsync(id, cancellationToken);

    [HttpPost("api/v1/clothes/{id:guid}/suggestions/{suggestionId:guid}/approve")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    public Task<ClothingDetail> Approve(Guid id, Guid suggestionId, EditClothingRequest request, CancellationToken cancellationToken) =>
        recognition.ReviewAsync(id, suggestionId, request.ToPatch(), false, cancellationToken);

    [HttpPost("api/v1/clothes/{id:guid}/suggestions/{suggestionId:guid}/discard")]
    [ProducesResponseType<ClothingDetail>(StatusCodes.Status200OK)]
    public Task<ClothingDetail> Discard(Guid id, Guid suggestionId, ExpectedVersionRequest request, CancellationToken cancellationToken) =>
        recognition.ReviewAsync(id, suggestionId, new ClothingPatch { ExpectedVersion = request.ExpectedVersion }, true, cancellationToken);
}
